using Microsoft.EntityFrameworkCore;
using Infrastructure.Persistence;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Api.DTOs;
using Application.Common.Developer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace ToolSnap.IntegrationTests.Http;

/// <summary>Доступ розробника до компанії та «Запит розробнику».</summary>
[Collection(ApiCollection.Name)]
public partial class DeveloperAccessTests(ApiFactory factory)
{
    private static async Task<(string Code, Guid Id)> GrantAsync(
        TestCompany company, Dictionary<string, string> permissions)
    {
        var created = await (await company.Client.PostAsJsonAsync("developer-access",
            new CreateDeveloperGrantDto(permissions, 24))).ReadAsync<CreatedDeveloperGrantDto>();
        return (created.Code, created.Id);
    }

    private static async Task<HttpClient> DeveloperInAsync(TestCompany company, Dictionary<string, string> permissions)
    {
        var (code, _) = await GrantAsync(company, permissions);
        var developer = await company.LoginAsync(ApiFactory.AppDeveloperEmail);
        (await developer.PostAsJsonAsync("developer/redeem", new RedeemDeveloperCodeDto(code))).EnsureSuccessStatusCode();
        developer.DefaultRequestHeaders.Add("X-Developer-Company", company.Owner.CompanyId.ToString());
        return developer;
    }

    [GeneratedRegex(@"\{[^}]*\}")]
    private static partial Regex Parameter();

    [Fact]
    public async Task An_expired_access_closes_at_once()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var developer = await DeveloperInAsync(company, new() { ["tools.catalog"] = "view" });
        var before = await developer.GetAsync("tools");

        using (var scope = factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var past = DateTime.UtcNow.AddMinutes(-1);
            await context.DeveloperGrants.Where(g => g.CompanyId == company.Owner.CompanyId)
                .ExecuteUpdateAsync(set => set.SetProperty(g => g.ExpiresAt, past));
        }

        var after = await developer.GetAsync("tools");
        // Без доступу запис для цієї компанії став би спільним для всіх.
        var shared = await developer.PostAsJsonAsync("tool-types", new CreateToolTypeDto($"Чужий {Guid.NewGuid():N}"));

        Assert.Equal(HttpStatusCode.OK, before.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, after.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, shared.StatusCode);
    }

    [Fact]
    public async Task Without_a_permission_every_company_route_answers_403()
    {
        var company = await TestCompany.RegisterAsync(factory);
        // Доступ є, але дозволено лише те, чого перевірка нижче не торкається.
        var developer = await DeveloperInAsync(company, new() { ["overview"] = "view" });
        var granted = new Dictionary<string, string> { ["overview"] = "view" };

        var endpoints = factory.Services.GetServices<EndpointDataSource>()
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Where(e => e.Metadata.GetMetadata<IAllowAnonymous>() is null
                        && e.Metadata.GetMetadata<IAuthorizeData>() is not null)
            .SelectMany(e => e.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods
                .Select(method => (method, template: e.RoutePattern.RawText!.Trim('/'))) ?? [])
            .ToList();

        var open = new List<string>();
        foreach (var (method, template) in endpoints)
        {
            var normalized = Regex.Replace(template, @"\{(\w+)(:[^}]+)?\}", "{$1}");
            if (DeveloperPermissions.Allows(granted, method, normalized))
                continue;
            var url = Parameter().Replace(template, Guid.NewGuid().ToString());
            var response = await developer.SendAsync(new HttpRequestMessage(new HttpMethod(method), url));
            // 415 — маршрут із файлом відхиляє порожнє тіло ще до будь-яких перевірок.
            if (response.StatusCode is not (HttpStatusCode.Forbidden or HttpStatusCode.UnsupportedMediaType))
                open.Add($"{method} {template} -> {(int)response.StatusCode}");
        }

        Assert.True(endpoints.Count > 150);
        Assert.True(open.Count == 0, string.Join(Environment.NewLine, open));
    }

    [Fact]
    public async Task A_developer_sees_only_what_was_granted_and_the_owner_sees_the_changes()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var (_, worker) = await company.AddUserAsync("worker");
        var plain = await company.LoginAsync(ApiFactory.AppDeveloperEmail);
        var before = await plain.GetAsync("locations");
        var developer = await DeveloperInAsync(company,
            new() { ["people.locations"] = "edit", ["tools.catalog"] = "view" });

        var tools = await developer.GetAsync("tools");
        var addTool = await developer.PostAsJsonAsync("tools", new { });
        var users = await developer.GetAsync("users");
        var type = (await (await developer.GetAsync("location-types")).ReadAsync<List<LocationTypeDto>>())[0].Id;
        var location = await developer.PostAsJsonAsync("locations", new CreateLocationDto(
            $"dev-{Guid.NewGuid():N}", type, null, 50, 30));
        var access = await (await company.Client.GetAsync("developer-access")).ReadAsync<DeveloperAccessDto>();
        var byWorker = await worker.GetAsync("developer-access");
        var byDeveloper = await developer.GetAsync("developer-access");
        var foreign = await TestCompany.RegisterAsync(factory);
        developer.DefaultRequestHeaders.Remove("X-Developer-Company");
        developer.DefaultRequestHeaders.Add("X-Developer-Company", foreign.Owner.CompanyId.ToString());
        var elsewhere = await developer.GetAsync("locations");

        Assert.Equal(HttpStatusCode.Forbidden, before.StatusCode);
        Assert.Equal(HttpStatusCode.OK, tools.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, addTool.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, users.StatusCode);
        Assert.True(location.IsSuccessStatusCode, await location.Content.ReadAsStringAsync());
        Assert.Contains(access.Journal, a => a.Method == "enter");
        Assert.Contains(access.Journal, a => a.Method == "POST" && a.Path == "/locations" && a.DeveloperName != null);
        Assert.Equal("active", Assert.Single(access.Grants).State);
        Assert.Equal(HttpStatusCode.Forbidden, byWorker.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, byDeveloper.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, elsewhere.StatusCode);
    }

    [Fact]
    public async Task What_a_developer_adds_inside_a_company_belongs_to_that_company()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var other = await TestCompany.RegisterAsync(factory);
        var developer = await DeveloperInAsync(company,
            new() { ["settings.dictionaries"] = "edit", ["settings.import"] = "edit" });
        var title = $"type-{Guid.NewGuid():N}";

        (await developer.PostAsJsonAsync("tool-types", new CreateToolTypeDto(title))).EnsureSuccessStatusCode();
        var row = new ImportRequestDto(null, null, [new ImportRowDto(2, new() { ["name"] = "x" })]);
        var tools = await developer.PostAsJsonAsync("import/tools/preview", row);
        var workers = await developer.PostAsJsonAsync("import/workers/preview", row);

        Assert.Contains(await TypesAsync(company), t => t == title);
        Assert.DoesNotContain(await TypesAsync(other), t => t == title);
        Assert.Equal(HttpStatusCode.OK, tools.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, workers.StatusCode);

        static async Task<List<string>> TypesAsync(TestCompany of) =>
            (await (await of.Client.GetAsync("tool-types")).ReadAsync<List<ToolTypeDto>>()).Select(t => t.Title).ToList();
    }

    [Fact]
    public async Task The_code_works_once_has_limited_attempts_and_access_can_be_revoked()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var developer = await company.LoginAsync(ApiFactory.AppDeveloperEmail);
        var (code, id) = await GrantAsync(company, new() { ["tools.catalog"] = "view" });
        var (burned, _) = await GrantAsync(company, new() { ["tools.catalog"] = "view" });

        for (var i = 0; i < 5; i++)
            await developer.PostAsJsonAsync("developer/redeem",
                new RedeemDeveloperCodeDto(burned.Split('-')[0] + "-WRONGWRONG"));
        var afterAttempts = await developer.PostAsJsonAsync("developer/redeem", new RedeemDeveloperCodeDto(burned));
        var first = await developer.PostAsJsonAsync("developer/redeem", new RedeemDeveloperCodeDto(code));
        var second = await developer.PostAsJsonAsync("developer/redeem", new RedeemDeveloperCodeDto(code));
        developer.DefaultRequestHeaders.Add("X-Developer-Company", company.Owner.CompanyId.ToString());
        var seen = await developer.GetAsync("tools");
        (await company.Client.DeleteAsync($"developer-access/{id}")).EnsureSuccessStatusCode();
        var revoked = await developer.GetAsync("tools");
        var never = await company.Client.PostAsJsonAsync("developer-access", new CreateDeveloperGrantDto(
            new Dictionary<string, string> { ["people.roles"] = "edit" }, 24));

        Assert.Equal(HttpStatusCode.BadRequest, afterAttempts.StatusCode);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, second.StatusCode);
        Assert.Equal(HttpStatusCode.OK, seen.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, revoked.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, never.StatusCode);
    }

    [Fact]
    public async Task A_request_is_seen_by_the_company_and_the_developer()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var (_, admin) = await company.AddUserAsync("admin");
        var (_, worker) = await company.AddUserAsync("worker");
        MultipartFormDataContent Form() => new()
        {
            { new StringContent("idea"), "Type" },
            { new StringContent("Додайте темний звіт"), "Text" },
            {
                new ByteArrayContent([0xFF, 0xD8, 0xFF, 0xD9])
                    { Headers = { ContentType = new MediaTypeHeaderValue("image/jpeg") } },
                "File", "screen.jpg"
            }
        };

        var created = await (await admin.PostAsync("developer-requests", Form())).ReadAsync<DeveloperRequestDto>();
        var byWorker = await worker.PostAsync("developer-requests", Form());
        var mine = await (await company.Client.GetAsync("developer-requests")).ReadAsync<List<DeveloperRequestDto>>();
        var developer = await company.LoginAsync(ApiFactory.AppDeveloperEmail);
        var all = await (await developer.GetAsync("developer/requests")).ReadAsync<List<DeveloperRequestDto>>();
        var file = await developer.GetAsync($"developer/requests/{created.Id}/file");
        (await developer.PatchAsJsonAsync($"developer/requests/{created.Id}",
            new SetDeveloperRequestStatusDto("done"))).EnsureSuccessStatusCode();
        var after = await (await admin.GetAsync("developer-requests")).ReadAsync<List<DeveloperRequestDto>>();

        Assert.Equal(HttpStatusCode.Forbidden, byWorker.StatusCode);
        Assert.Equal(created.Id, Assert.Single(mine).Id);
        Assert.NotNull(mine[0].AuthorName);
        Assert.NotNull(all.Single(r => r.Id == created.Id).CompanyName);
        Assert.True(file.IsSuccessStatusCode);
        Assert.Equal("done", after.Single().Status);
    }
}
