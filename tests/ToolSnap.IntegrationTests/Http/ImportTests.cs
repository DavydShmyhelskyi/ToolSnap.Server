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

    // Мінімальний рядок інструмента: з унікальним серійним номером.
    private static ImportRowDto ToolRow(int number, string? serial = null, params (string Key, string? Value)[] more) =>
        Row(number, [("toolType", "дриль"), ("status", "доступний"), ("serialNumber", serial ?? Unique("sn")), .. more]);

    private static string Unique(string prefix) => $"{prefix}-{Guid.NewGuid():N}"[..18];

    [Fact]
    public async Task Schemas_describe_every_tab_with_the_companys_dictionary_values()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var brand = Unique("brand");
        (await company.Client.PostAsJsonAsync("brands", new CreateBrandDto(brand))).EnsureSuccessStatusCode();

        var schemas = await (await company.Client.GetAsync("import/schemas")).ReadAsync<ImportSchemasDto>();

        Assert.Equal(["tools", "locations", "workers", "vehicles"],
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

        // Приклад у шаблоні має бути значенням зі списку: його копіюють у свої файли.
        Assert.All(schemas.Types.SelectMany(t => t.Columns.Select(c => (t.Type, Column: c)))
                .Where(x => !x.Column.AllowNew && x.Column.Choices is { Count: > 0 }),
            x => Assert.Contains(x.Column.Example, x.Column.Choices!, StringComparer.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Workers_with_plus_phones_are_created_and_then_updated_without_losing_data()
    {
        var client = (await TestCompany.RegisterAsync(factory)).Client;
        var username = Unique("w");
        var phone = $"+38067{Random.Shared.Next(1000000, 9999999)}";

        var created = await ResultAsync(await PostAsync(client, "workers", "commit", null, Hash(),
            Row(2, ("fullName", "Петро Перший"), ("username", username), ("phone", phone))));
        var updated = await ResultAsync(await PostAsync(client, "workers", "commit", "update", Hash(),
            Row(2, ("fullName", "Петро Другий"), ("username", username))));

        Assert.Empty(created.Errors);
        Assert.Equal(1, created.Created);
        Assert.Empty(updated.Errors);
        Assert.Equal(1, updated.Updated);
        var user = (await (await client.GetAsync("users")).ReadAsync<List<UserDto>>()).Single(u => u.Username == username);
        Assert.Equal(("Петро Другий", phone), (user.FullName, user.Phone));
    }

    [Fact]
    public async Task An_import_does_not_tell_whose_phone_is_registered_elsewhere()
    {
        var phone = $"067{Random.Shared.Next(1000000, 9999999)}";
        var stranger = (await TestCompany.RegisterAsync(factory)).Client;
        Assert.Empty((await ResultAsync(await PostAsync(stranger, "workers", "commit", null, Hash(),
            Row(2, ("fullName", "Чужа Людина"), ("username", Unique("w")), ("phone", phone))))).Errors);
        var client = (await TestCompany.RegisterAsync(factory)).Client;

        async Task<string> AskAsync(string username) => Assert.Single((await ResultAsync(await PostAsync(client, "workers",
            "commit", null, Hash(), Row(2, ("fullName", "Хтось"), ("username", username))))).Errors).Message;

        Assert.Equal(await AskAsync("0999999999"), await AskAsync(phone));
    }

    [Fact]
    public async Task Updating_workers_without_a_role_column_keeps_the_role()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var (admin, _) = await company.AddUserAsync("admin");

        var result = await ResultAsync(await PostAsync(company.Client, "workers", "commit", "update", Hash(),
            Row(2, ("fullName", "Новий Адмін"), ("username", admin.Username))));

        Assert.Equal((0, 1), (result.Errors.Count, result.Updated));
        var user = (await (await company.Client.GetAsync("users")).ReadAsync<List<UserDto>>()).Single(u => u.Id == admin.Id);
        Assert.Equal(("Новий Адмін", admin.RoleId), (user.FullName, user.RoleId));
    }

    [Theory]
    [InlineData("skip")]
    [InlineData("update")]
    public async Task A_login_of_another_company_is_an_error_not_a_skipped_row(string mode)
    {
        var client = (await TestCompany.RegisterAsync(factory)).Client;
        var (foreign, _) = await (await TestCompany.RegisterAsync(factory)).AddUserAsync("worker");

        var result = await ResultAsync(await PostAsync(client, "workers", "commit", mode, Hash(),
            Row(2, ("fullName", "Петро"), ("username", foreign.Username))));

        Assert.Equal("username", Assert.Single(result.Errors).Column);
    }

    [Fact]
    public async Task After_the_limit_a_taken_login_and_a_free_one_get_the_same_answer()
    {
        await using var host = factory.WithWebHostBuilder(b => b.UseSetting("Login:MaxTakenLogins", "2"));
        var company = await TestCompany.RegisterAsync(factory);
        var (foreign, _) = await (await TestCompany.RegisterAsync(factory)).AddUserAsync("worker");
        var client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = company.Client.DefaultRequestHeaders.Authorization;
        ImportRowDto Worker(int number, string login) => Row(number, ("fullName", "Петро"), ("username", login));

        var result = await ResultAsync(await PostAsync(client, "workers", "preview", "skip", null,
            Worker(2, foreign.Username!), Worker(3, foreign.Username!),
            Worker(4, foreign.Username!), Worker(5, $"free{Guid.NewGuid():N}"[..20])));

        var (taken, free) = (result.Errors.Single(e => e.Row == 4), result.Errors.Single(e => e.Row == 5));
        Assert.Equal((free.Column, free.Message), (taken.Column, taken.Message));
    }

    [Fact]
    public async Task The_same_file_sent_twice_at_once_is_imported_once()
    {
        var client = (await TestCompany.RegisterAsync(factory)).Client;
        var (hash, row) = (Hash(), ToolRow(2));

        var results = await Task.WhenAll(Enumerable.Range(0, 4)
            .Select(async _ => await ResultAsync(await PostAsync(client, "tools", "commit", null, hash, row))));

        Assert.Single(results, r => r.Applied);
        Assert.Single(await (await client.GetAsync("tools")).ReadAsync<List<ToolDto>>());
    }

    [Fact]
    public async Task Preview_counts_without_saving_and_commit_saves_the_same()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var client = company.Client;
        var rows = new[] { ToolRow(2), ToolRow(3) };

        var preview = await ResultAsync(await PostAsync(client, "tools", "preview", null, null, rows));
        var before = await (await client.GetAsync("tools")).ReadAsync<List<ToolDto>>();
        var committed = await ResultAsync(await PostAsync(client, "tools", "commit", null, Hash(), rows));
        var saved = await (await client.GetAsync("tools")).ReadAsync<List<ToolDto>>();

        Assert.False(preview.Applied);
        Assert.Equal(2, preview.Created);
        Assert.Empty(before);
        Assert.True(committed.Applied);
        Assert.Equal((2, 0, 0), (committed.Created, committed.Updated, committed.Skipped));
        Assert.All(rows, r => Assert.Contains(saved, t => t.SerialNumber == r.Cells!["serialNumber"]));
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
    public async Task Skip_invalid_imports_only_the_valid_rows_and_reports_the_rest()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var client = company.Client;
        var good = Unique("loc-ok");
        var rows = new[]
        {
            Row(2, ("name", good), ("type", "склад"), ("latitude", "50.45"), ("longitude", "30.52")),
            Row(3, ("name", Unique("loc-bad")), ("type", "не існує"), ("latitude", "50"), ("longitude", "30")),
            Row(4, ("name", Unique("loc-nocoords")), ("type", "склад"), ("address", "Десь"))
        };

        var preview = await (await client.PostAsJsonAsync("import/locations/preview",
            new ImportRequestDto(null, null, rows, true))).ReadAsync<ImportResultDto>();
        Assert.False(preview.Applied);
        Assert.Equal(1, preview.Created);
        Assert.Equal([3, 4], preview.Errors.Select(e => e.Row).Order().ToArray());
        Assert.Empty(await (await client.GetAsync("locations")).ReadAsync<List<LocationDto>>());

        var result = await (await client.PostAsJsonAsync("import/locations/commit",
            new ImportRequestDto(null, Hash(), rows, true))).ReadAsync<ImportResultDto>();
        var saved = await (await client.GetAsync("locations")).ReadAsync<List<LocationDto>>();

        Assert.True(result.Applied);
        Assert.Equal(1, result.Created);
        Assert.Equal([3, 4], result.Errors.Select(e => e.Row).Order().ToArray());
        Assert.Contains("Координати не визначено", result.Errors.Single(e => e.Row == 4).Message);
        Assert.Equal([good], saved.Select(l => l.Name).ToArray());
    }

    [Fact]
    public async Task Skip_invalid_saves_nothing_when_every_row_is_invalid_and_the_default_stays_all_or_nothing()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var client = company.Client;
        var bad = Row(2, ("name", Unique("loc-bad")), ("type", "не існує"), ("latitude", "1"), ("longitude", "1"));
        var good = Row(3, ("name", Unique("loc-ok")), ("type", "склад"), ("latitude", "1"), ("longitude", "1"));

        var allBad = await (await client.PostAsJsonAsync("import/locations/commit",
            new ImportRequestDto(null, Hash(), [bad], true))).ReadAsync<ImportResultDto>();
        var strict = await ResultAsync(await PostAsync(client, "locations", "commit", null, Hash(), bad, good));

        Assert.False(allBad.Applied);
        Assert.False(strict.Applied);
        Assert.Empty(await (await client.GetAsync("locations")).ReadAsync<List<LocationDto>>());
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
    public async Task Missing_type_brand_and_model_are_created_together_with_the_tool()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var client = company.Client;
        var type = Unique("type");
        var brand = Unique("brand");
        var model = Unique("model");

        var preview = await ResultAsync(await PostAsync(client, "tools", "preview", null, null,
            Row(2, ("toolType", type), ("brand", brand), ("model", model), ("status", "доступний"))));
        var brandsBefore = await (await client.GetAsync("brands")).ReadAsync<List<BrandDto>>();
        var committed = await ResultAsync(await PostAsync(client, "tools", "commit", null, Hash(),
            Row(2, ("toolType", type), ("brand", brand), ("model", model), ("status", "доступний")),
            Row(3, ("toolType", type), ("brand", brand), ("model", model), ("status", "доступний"))));
        var brands = await (await client.GetAsync("brands")).ReadAsync<List<BrandDto>>();
        var models = await (await client.GetAsync("models")).ReadAsync<List<ModelDto>>();
        var noBrand = await ResultAsync(await PostAsync(client, "tools", "preview", null, null,
            Row(2, ("toolType", type), ("model", model), ("status", "доступний"))));

        Assert.Equal(1, preview.Created);
        Assert.DoesNotContain(brandsBefore, b => b.Title == brand.ToLowerInvariant());
        Assert.Equal(2, committed.Created);
        Assert.Single(brands.Where(b => b.Title == brand.ToLowerInvariant()));
        Assert.Single(models.Where(m => m.Title == model.ToLowerInvariant()));
        Assert.Equal("brand", Assert.Single(noBrand.Errors).Column);
    }

    [Fact]
    public async Task Workers_are_created_with_a_temporary_password_shown_once()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var client = company.Client;
        var username = Unique("worker");

        var preview = await ResultAsync(await PostAsync(client, "workers", "preview", null, null,
            Row(2, ("fullName", "Петро Іваненко"), ("username", username))));
        var result = await ResultAsync(await PostAsync(client, "workers", "commit", null, Hash(),
            Row(2, ("fullName", "Петро Іваненко"), ("username", username), ("role", "працівник"), ("phone", $"050{Random.Shared.Next(1000000, 9999999)}"))));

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
        var row = Row(2, ("fullName", "Нова Адмінка"), ("username", Unique("adm")), ("role", "адміністратор"));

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
        var rows = new[] { ToolRow(2) };

        var first = await ResultAsync(await PostAsync(client, "tools", "commit", null, hash, rows));
        var second = await ResultAsync(await PostAsync(client, "tools", "commit", null, hash, rows));

        Assert.True(first.Applied);
        Assert.False(second.Applied);
        Assert.True(second.AlreadyImported);
        Assert.Equal(1, second.Created);
        Assert.Single(await (await client.GetAsync("tools")).ReadAsync<List<ToolDto>>());
    }

    [Fact]
    public async Task Formulas_and_oversized_cells_are_refused_but_negative_coordinates_are_fine()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var client = company.Client;

        var result = await ResultAsync(await PostAsync(client, "tools", "preview", null, null,
            Row(2, ("toolType", "=HYPERLINK(\"http://evil\")"), ("status", "доступний")),
            Row(3, ("toolType", "+cmd|' /C calc'!A0"), ("status", "доступний")),
            Row(4, ("toolType", "@SUM(1+1)"), ("status", "доступний")),
            Row(5, ("toolType", "-2+3"), ("status", "доступний")),
            Row(6, ("toolType", new string('a', 600)), ("status", "доступний")),
            Row(7, ("toolType", "Нормальний"), ("status", "доступний")),
            Row(8, ("toolType", "bad\u0007bell"), ("status", "доступний"))));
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

        var tooMany = await PostAsync(client, "tools", "preview", null, null,
            Enumerable.Range(2, 4).Select(i => ToolRow(i)).ToArray());
        var empty = await PostAsync(company.Client, "tools", "preview", null, null);
        var unknown = await PostAsync(company.Client, "brands", "preview", null, null, ToolRow(2));
        var noHash = await PostAsync(company.Client, "tools", "commit", null, null, ToolRow(2));
        var badMode = await PostAsync(company.Client, "tools", "preview", "overwrite", null, ToolRow(2));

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
        var demo = await PostAsync(client, "tools", "commit", null, Hash(), ToolRow(2));
        (await client.PostAsJsonAsync("subscription/pay", new PayDto("month"))).EnsureSuccessStatusCode();
        var paid = await PostAsync(client, "tools", "commit", null, Hash(), ToolRow(2));

        using (var scope = host.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Subscriptions.IgnoreQueryFilters()
                .Where(s => s.CompanyId == owner.CompanyId)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.ActiveUntil, DateTime.UtcNow.AddDays(-60)));
        var restricted = await PostAsync(client, "tools", "commit", null, Hash(), ToolRow(2));

        Assert.Equal(HttpStatusCode.PaymentRequired, demo.StatusCode);
        Assert.Equal(HttpStatusCode.OK, paid.StatusCode);
        Assert.Equal(HttpStatusCode.PaymentRequired, restricted.StatusCode);
    }

    [Fact]
    public async Task Vehicles_are_matched_by_plate_and_create_their_category_brand_and_model()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var client = company.Client;
        var plate = $"AA{Random.Shared.Next(1000, 9999)}{(char)('A' + Random.Shared.Next(26))}{(char)('A' + Random.Shared.Next(26))}";
        var category = Unique("kind");
        var brand = Unique("make");
        var model = Unique("model");
        var row = Row(2, ("category", category), ("brand", brand), ("model", model), ("status", "простій"),
            ("plateNumber", plate.ToLowerInvariant()), ("year", "2019"), ("price", "2 500 000"), ("unit", "мотогодини"));

        var preview = await ResultAsync(await PostAsync(client, "vehicles", "preview", null, null, row));
        var before = await (await client.GetAsync("vehicles")).ReadAsync<List<VehicleDto>>();
        var created = await ResultAsync(await PostAsync(client, "vehicles", "commit", null, Hash(), row));
        var again = await ResultAsync(await PostAsync(client, "vehicles", "commit", null, Hash(), row));
        var repriced = await ResultAsync(await PostAsync(client, "vehicles", "commit", "update", Hash(),
            Row(2, ("category", category), ("brand", brand), ("model", model), ("status", "простій"),
                ("plateNumber", plate), ("price", "3000000"))));
        var saved = (await (await client.GetAsync("vehicles")).ReadAsync<List<VehicleDto>>()).Single(v => v.PlateNumber == plate);

        Assert.Equal(1, preview.Created);
        Assert.Empty(before);
        Assert.Equal(1, created.Created);
        Assert.Equal((0, 1), (again.Created, again.Skipped));
        Assert.Equal(1, repriced.Updated);
        Assert.Equal(3000000m, saved.Price);
    }

    [Fact]
    public async Task Vehicle_rows_need_a_plate_or_vin_and_a_sensible_year()
    {
        var company = await TestCompany.RegisterAsync(factory);

        var result = await ResultAsync(await PostAsync(company.Client, "vehicles", "preview", null, null,
            Row(2, ("category", "самоскид"), ("status", "простій")),
            Row(3, ("category", "самоскид"), ("status", "простій"), ("vin", Unique("vin")), ("year", "1850")),
            Row(4, ("category", "самоскид"), ("status", "простій"), ("vin", Unique("vin2")), ("unit", "літри")),
            Row(5, ("category", "самоскид"), ("status", "простій"), ("vin", Unique("vin3")), ("year", "2020"))));

        Assert.Equal([2, 3, 4], result.Errors.Select(e => e.Row).Order().ToArray());
        Assert.Equal("plateNumber", result.Errors.Single(e => e.Row == 2).Column);
        Assert.Equal("year", result.Errors.Single(e => e.Row == 3).Column);
        Assert.Equal("unit", result.Errors.Single(e => e.Row == 4).Column);
    }
}
