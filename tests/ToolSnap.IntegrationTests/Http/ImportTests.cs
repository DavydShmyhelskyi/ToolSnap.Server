using System.Net;
using System.Net.Http.Json;
using Api.DTOs;
using Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace ToolSnap.IntegrationTests.Http;

/// <summary>Імпорт з Excel: перевірка без збереження, все або нічого, ізоляція, повторний імпорт, підписка.</summary>
[Collection(ApiCollection.Name)]
public class ImportTests(ApiFactory factory)
{
    private static string Hash() => Convert.ToHexStringLower(Guid.NewGuid().ToByteArray().Concat(Guid.NewGuid().ToByteArray())
        .Concat(Guid.NewGuid().ToByteArray()).Concat(Guid.NewGuid().ToByteArray()).Take(32).ToArray());

    private static ImportRowDto Row(int number, params (string Key, string? Value)[] cells) =>
        new(number, cells.ToDictionary(c => c.Key, c => c.Value));

    private static Task<HttpResponseMessage> PostAsync(
        HttpClient client, string type, string action, string? mode, string? hash, params ImportRowDto[] rows) =>
        client.PostAsJsonAsync($"import/{type}/{action}", new ImportRequestDto(mode, hash, rows));

    private static async Task<ImportResultDto> ResultAsync(HttpResponseMessage response) =>
        await response.ReadAsync<ImportResultDto>();

    private static string Unique(string prefix) => $"{prefix}-{Guid.NewGuid():N}"[..18];

    [Fact]
    public async Task Schemas_describe_every_tab_with_the_companys_dictionary_values()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var brand = Unique("brand");
        (await company.Client.PostAsJsonAsync("brands", new CreateBrandDto(brand))).EnsureSuccessStatusCode();

        var schemas = await (await company.Client.GetAsync("import/schemas")).ReadAsync<ImportSchemasDto>();

        Assert.Equal(["tools", "locations", "workers", "brands", "tool-types", "models"],
            schemas.Types.Select(t => t.Type).ToArray());
        Assert.True(schemas.MaxRows > 0 && schemas.MaxFileMegabytes > 0);
        Assert.All(schemas.Types, t =>
        {
            Assert.Contains(t.Columns, c => c.Key == t.KeyColumn);
            Assert.All(t.Columns, c => Assert.False(string.IsNullOrWhiteSpace(c.Help)));
        });
        var tools = schemas.Types.Single(t => t.Type == "tools");
        Assert.Contains(brand, tools.Columns.Single(c => c.Key == "brand").Choices!);
        Assert.Contains("доступний", tools.Columns.Single(c => c.Key == "status").Choices!);
        Assert.Contains("склад", schemas.Types.Single(t => t.Type == "locations").Columns.Single(c => c.Key == "type").Choices!);
    }

    [Fact]
    public async Task Preview_counts_without_saving_and_commit_saves_the_same()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var client = company.Client;
        var rows = new[]
        {
            Row(2, ("title", Unique("brand-a"))),
            Row(3, ("title", Unique("brand-b")))
        };

        var preview = await ResultAsync(await PostAsync(client, "brands", "preview", null, null, rows));
        var after = await (await client.GetAsync("brands")).ReadAsync<List<BrandDto>>();
        var hash = Hash();
        var committed = await ResultAsync(await PostAsync(client, "brands", "commit", null, hash, rows));
        var saved = await (await client.GetAsync("brands")).ReadAsync<List<BrandDto>>();

        Assert.False(preview.Applied);
        Assert.Equal(2, preview.Created);
        Assert.DoesNotContain(after, b => rows.Any(r => r.Cells!["title"] == b.Title));
        Assert.True(committed.Applied);
        Assert.Equal((2, 0, 0), (committed.Created, committed.Updated, committed.Skipped));
        Assert.All(rows, r => Assert.Contains(saved, b => b.Title == r.Cells!["title"]!.ToLowerInvariant()));
    }

    [Fact]
    public async Task One_bad_row_cancels_the_whole_import_and_errors_name_the_row_and_column()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var client = company.Client;
        var good = Unique("loc-ok");

        var result = await ResultAsync(await PostAsync(client, "locations", "commit", null, Hash(),
            Row(2, ("name", good), ("type", "склад"), ("latitude", "50,45"), ("longitude", "30.52")),
            Row(3, ("name", Unique("loc-bad")), ("type", "не існує"), ("latitude", "50"), ("longitude", "30")),
            Row(4, ("name", Unique("loc-bad2")), ("type", "склад"), ("latitude", "95"), ("longitude", "30")),
            Row(5, ("name", ""), ("type", "склад"), ("latitude", "1"), ("longitude", "1"))));

        var saved = await (await client.GetAsync("locations")).ReadAsync<List<LocationDto>>();
        Assert.False(result.Applied);
        Assert.Equal(1, result.Created);
        Assert.Equal([3, 4, 5], result.Errors.Select(e => e.Row).Order().ToArray());
        Assert.Equal("type", result.Errors.Single(e => e.Row == 3).Column);
        Assert.Equal("latitude", result.Errors.Single(e => e.Row == 4).Column);
        Assert.Equal("name", result.Errors.Single(e => e.Row == 5).Column);
        Assert.DoesNotContain(saved, l => l.Name == good);
    }

    [Fact]
    public async Task Skip_leaves_existing_records_and_update_changes_them()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var client = company.Client;
        var name = Unique("loc");
        (await PostAsync(client, "locations", "commit", null, Hash(),
            Row(2, ("name", name), ("type", "склад"), ("address", "Старо"), ("latitude", "50"), ("longitude", "30"))))
            .EnsureSuccessStatusCode();
        var changed = Row(2, ("name", name), ("type", "склад"), ("address", "Нова"), ("latitude", "51"), ("longitude", "31"));

        var skipped = await ResultAsync(await PostAsync(client, "locations", "commit", "skip", Hash(), changed));
        var afterSkip = (await (await client.GetAsync("locations")).ReadAsync<List<LocationDto>>()).Single(l => l.Name == name);
        var updated = await ResultAsync(await PostAsync(client, "locations", "commit", "update", Hash(), changed));
        var afterUpdate = (await (await client.GetAsync("locations")).ReadAsync<List<LocationDto>>()).Single(l => l.Name == name);

        Assert.Equal((0, 0, 1), (skipped.Created, skipped.Updated, skipped.Skipped));
        Assert.Equal("Старо", afterSkip.Address);
        Assert.Equal((0, 1, 0), (updated.Created, updated.Updated, updated.Skipped));
        Assert.Equal("Нова", afterUpdate.Address);
        Assert.Equal(51, afterUpdate.Latitude);
    }

    [Fact]
    public async Task Tools_are_matched_by_serial_number_and_reach_the_phones_through_sync()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var client = company.Client;
        var serial = Unique("sn");
        var cursor = (await (await client.PostAsJsonAsync("sync", new SyncRequestDto(null))).ReadAsync<SyncResponseDto>()).Cursor;
        var row = Row(2, ("toolType", "дриль"), ("status", "доступний"), ("serialNumber", serial), ("price", "3 200,50"));

        var created = await ResultAsync(await PostAsync(client, "tools", "commit", null, Hash(), row));
        var sync = await (await client.PostAsJsonAsync("sync", new SyncRequestDto(cursor))).ReadAsync<SyncResponseDto>();
        var again = await ResultAsync(await PostAsync(client, "tools", "commit", null, Hash(), row));
        var repriced = await ResultAsync(await PostAsync(client, "tools", "commit", "update", Hash(),
            Row(2, ("toolType", "дриль"), ("status", "доступний"), ("serialNumber", serial.ToUpperInvariant()), ("price", "4000"))));

        Assert.Equal(1, created.Created);
        Assert.Contains(sync.Changed.Tools, t => t.SerialNumber == serial);
        Assert.Equal((0, 1), (again.Created, again.Skipped));
        Assert.Equal(1, repriced.Updated);
        var tools = await (await client.GetAsync("tools")).ReadAsync<List<ToolDto>>();
        Assert.Equal(4000m, tools.Single(t => string.Equals(t.SerialNumber, serial, StringComparison.OrdinalIgnoreCase)).Price);
    }

    [Fact]
    public async Task Models_and_tools_resolve_brand_and_model_from_the_dictionaries()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var client = company.Client;
        var brand = Unique("brand");
        (await PostAsync(client, "brands", "commit", null, Hash(), Row(2, ("title", brand)))).EnsureSuccessStatusCode();
        var model = Unique("model");

        var models = await ResultAsync(await PostAsync(client, "models", "commit", null, Hash(),
            Row(2, ("title", model), ("brand", brand), ("toolType", "дриль"))));
        var tools = await ResultAsync(await PostAsync(client, "tools", "preview", null, null,
            Row(2, ("toolType", "дриль"), ("brand", brand), ("model", model), ("status", "доступний"), ("serialNumber", Unique("sn"))),
            Row(3, ("toolType", "дриль"), ("brand", brand), ("model", "немає такої"), ("status", "доступний")),
            Row(4, ("toolType", "дриль"), ("model", model), ("status", "доступний"))));

        Assert.Equal(1, models.Created);
        Assert.Equal(1, tools.Created);
        Assert.Equal([3, 4], tools.Errors.Select(e => e.Row).ToArray());
    }

    [Fact]
    public async Task Workers_are_created_with_a_temporary_password_shown_once()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var client = company.Client;
        var username = Unique("worker");

        var preview = await ResultAsync(await PostAsync(client, "workers", "preview", null, null,
            Row(2, ("fullName", "Петро Іваненко"), ("username", username), ("role", "worker"))));
        var result = await ResultAsync(await PostAsync(client, "workers", "commit", null, Hash(),
            Row(2, ("fullName", "Петро Іваненко"), ("username", username), ("role", "worker"), ("phone", $"050{Random.Shared.Next(1000000, 9999999)}"))));

        Assert.True(result.Applied, string.Join("; ", result.Errors.Select(e => $"{e.Row}/{e.Column}: {e.Message}")));
        var note = Assert.Single(result.Notes);
        Assert.Empty(preview.Notes);
        Assert.Equal(username, note.Key);
        Assert.False(string.IsNullOrEmpty(note.Secret));
        var signedIn = await factory.CreateClient().PostAsJsonAsync("auth/login",
            new global::Api.DTOs.LoginDto(null!, note.Secret, null, null, username));
        Assert.Equal(HttpStatusCode.OK, signedIn.StatusCode);
    }

    [Fact]
    public async Task An_admin_cannot_import_an_admin_but_the_owner_can()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var (_, admin) = await company.AddUserAsync("admin");
        var row = Row(2, ("fullName", "Нова Адмінка"), ("username", Unique("adm")), ("role", "admin"));

        var byAdmin = await ResultAsync(await PostAsync(admin, "workers", "preview", null, null, row));
        var byOwner = await ResultAsync(await PostAsync(company.Client, "workers", "preview", null, null, row));

        Assert.Equal(2, Assert.Single(byAdmin.Errors).Row);
        Assert.Empty(byOwner.Errors);
    }

    [Fact]
    public async Task The_same_file_is_never_imported_twice()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var client = company.Client;
        var hash = Hash();
        var rows = new[] { Row(2, ("title", Unique("brand"))) };

        var first = await ResultAsync(await PostAsync(client, "brands", "commit", null, hash, rows));
        var second = await ResultAsync(await PostAsync(client, "brands", "commit", null, hash, rows));

        Assert.True(first.Applied);
        Assert.False(second.Applied);
        Assert.True(second.AlreadyImported);
        Assert.Equal(1, second.Created);
        Assert.Single((await (await client.GetAsync("brands")).ReadAsync<List<BrandDto>>())
            .Where(b => b.Title == rows[0].Cells!["title"]!.ToLowerInvariant()));
    }

    [Fact]
    public async Task Formulas_and_oversized_cells_are_refused_but_negative_coordinates_are_fine()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var client = company.Client;

        var result = await ResultAsync(await PostAsync(client, "brands", "preview", null, null,
            Row(2, ("title", "=HYPERLINK(\"http://evil\")")),
            Row(3, ("title", "+cmd|' /C calc'!A0")),
            Row(4, ("title", "@SUM(1+1)")),
            Row(5, ("title", "-2+3")),
            Row(6, ("title", new string('a', 600))),
            Row(7, ("title", "Нормальний")),
            Row(8, ("title", "bad\u0007bell"))));
        var location = await ResultAsync(await PostAsync(client, "locations", "preview", null, null,
            Row(2, ("name", Unique("south")), ("type", "склад"), ("latitude", "-33.86"), ("longitude", "-70.6"))));

        Assert.Equal([2, 3, 4, 5, 6, 8], result.Errors.Select(e => e.Row).Order().ToArray());
        Assert.Equal(1, result.Created);
        Assert.Empty(location.Errors);
    }

    [Fact]
    public async Task Row_and_request_limits_are_enforced()
    {
        var company = await TestCompany.RegisterAsync(factory);
        await using var host = factory.WithWebHostBuilder(b => b.UseSetting("Import:MaxRows", "3"));
        var client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = company.Client.DefaultRequestHeaders.Authorization;

        var tooMany = await PostAsync(client, "brands", "preview", null, null,
            Enumerable.Range(2, 4).Select(i => Row(i, ("title", $"b{i}"))).ToArray());
        var empty = await PostAsync(company.Client, "brands", "preview", null, null);
        var unknown = await PostAsync(company.Client, "nothing", "preview", null, null, Row(2, ("title", "x")));
        var noHash = await PostAsync(company.Client, "brands", "commit", null, null, Row(2, ("title", "x")));
        var badMode = await PostAsync(company.Client, "brands", "preview", "overwrite", null, Row(2, ("title", "x")));

        Assert.Equal(HttpStatusCode.BadRequest, tooMany.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, noHash.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, badMode.StatusCode);
    }

    [Fact]
    public async Task Companies_are_isolated_and_workers_cannot_import()
    {
        var one = await TestCompany.RegisterAsync(factory);
        var two = await TestCompany.RegisterAsync(factory);
        var (_, worker) = await one.AddUserAsync("worker");
        var serial = Unique("sn");
        var tool = Row(2, ("toolType", "дриль"), ("status", "доступний"), ("serialNumber", serial));
        var hash = Hash();

        (await PostAsync(one.Client, "tools", "commit", null, hash, tool)).EnsureSuccessStatusCode();
        // Той самий файл в іншій компанії — це її власний імпорт, а не «уже було».
        var other = await ResultAsync(await PostAsync(two.Client, "tools", "commit", null, hash, tool));
        var foreignTools = await (await two.Client.GetAsync("tools")).ReadAsync<List<ToolDto>>();

        Assert.True(other.Applied);
        Assert.Single(foreignTools.Where(t => t.SerialNumber == serial));
        Assert.Equal(HttpStatusCode.Forbidden, (await worker.GetAsync("import/schemas")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await PostAsync(worker, "tools", "preview", null, null, tool)).StatusCode);
    }

    [Fact]
    public async Task Import_is_closed_without_a_paid_subscription_or_after_it_is_restricted()
    {
        await using var host = factory.WithWebHostBuilder(b =>
        {
            b.UseSetting("Subscription:Enforce", "true");
            b.UseSetting("Subscription:AllowStubPayments", "true");
        });
        var id = Guid.NewGuid().ToString("N");
        var owner = await (await host.CreateClient().PostAsJsonAsync("auth/register",
            new RegisterDto($"Owner {id}", $"owner-{id}@itest.local", TestCompany.Password, $"co-{id}")))
            .ReadAsync<AuthenticationResponseDto>();
        var client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", owner.AccessToken);
        var row = Row(2, ("title", Unique("brand")));

        var demo = await PostAsync(client, "brands", "commit", null, Hash(), row);
        (await client.PostAsJsonAsync("subscription/pay", new PayDto("month"))).EnsureSuccessStatusCode();
        var paid = await PostAsync(client, "brands", "commit", null, Hash(), row);

        using (var scope = host.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Subscriptions.IgnoreQueryFilters()
                .Where(s => s.CompanyId == owner.CompanyId)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.ActiveUntil, DateTime.UtcNow.AddDays(-60)));
        var restricted = await PostAsync(client, "brands", "commit", null, Hash(), Row(2, ("title", Unique("brand"))));

        Assert.Equal(HttpStatusCode.PaymentRequired, demo.StatusCode);
        Assert.Equal(HttpStatusCode.OK, paid.StatusCode);
        Assert.Equal(HttpStatusCode.PaymentRequired, restricted.StatusCode);
    }
}
