using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Api.Controllers;
using Api.DTOs;
using Api.Security;
using Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using ToolSnap.Detection;
using Xunit;

namespace ToolSnap.IntegrationTests.Http;

/// <summary>Порівняння фото «до» і «після»: лише підказка, лише за кнопкою й у межах денного ліміту.</summary>
[Collection(ApiCollection.Name)]
public class PhotoComparisonTests(ApiFactory factory)
{
    private sealed class FakeGemini : HttpMessageHandler
    {
        public int Calls;
        public string? Request;
        /// <summary>Скільки перших викликів відповісти «сервіс перевантажено».</summary>
        public int Overloaded;
        public string? Text = """
            {"comparable":true,"findings":[
              {"uk":"Тріщина біля патрона","en":"Crack near the chuck","confidence":1.4},
              {"uk":" ","en":"","confidence":0.9}]}
            """;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Calls++;
            Request = await request.Content!.ReadAsStringAsync(ct);
            if (Calls <= Overloaded) return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
            return Text is null
                ? new HttpResponseMessage(HttpStatusCode.InternalServerError)
                : new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(new
                    {
                        candidates = new[] { new { content = new { parts = new[] { new { text = Text } } } } }
                    })
                };
        }
    }

    private WebApplicationFactory<Program> Host(FakeGemini gemini) => factory.WithWebHostBuilder(b =>
    {
        b.UseSetting("ConnectionStrings:DefaultConnection",
            new Npgsql.NpgsqlConnectionStringBuilder(TestDatabase.ConnectionString)
            {
                ConnectionIdleLifetime = 2,
                ConnectionPruningInterval = 1
            }.ConnectionString);
        b.ConfigureTestServices(s => s.AddHttpClient<GeminiService>().ConfigurePrimaryHttpMessageHandler(() => gemini));
    });

    /// <summary>Репорт із прикладів презентації: пошкоджений дриль із фото видачі й повернення.</summary>
    private static async Task<(HttpClient Client, string Url, ComparePhotosDto Photos)> ReportAsync(
        WebApplicationFactory<Program> host, HttpClient signedIn)
    {
        var client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = signedIn.DefaultRequestHeaders.Authorization;
        client.DefaultRequestHeaders.Add(ShowcaseAccess.Header,
            signedIn.DefaultRequestHeaders.GetValues(ShowcaseAccess.Header));
        var report = (await (await client.GetAsync("damage-reports")).ReadAsync<List<DamageReportDto>>()).First();
        var details = await (await client.GetAsync($"damage-reports/{report.Id}")).ReadAsync<JsonElement>();
        var link = details.GetProperty("chain").EnumerateArray()
            .First(c => c.GetProperty("assignmentId").GetGuid() == report.AssignmentId);
        return (client, $"damage-reports/{report.Id}/comparisons", new ComparePhotosDto(
            link.GetProperty("takePhotoSessionId").GetGuid(), link.GetProperty("returnPhotoSessionId").GetGuid()));
    }

    [Fact]
    public async Task Ai_hints_are_saved_and_change_nothing_else()
    {
        var gemini = new FakeGemini();
        await using var host = Host(gemini);
        var showcase = await ShowcaseTests.EnterAsync(await TestCompany.RegisterAsync(factory));
        var (client, url, photos) = await ReportAsync(host, showcase);
        var before = await (await client.GetAsync("damage-reports")).Content.ReadAsStringAsync();
        var debts = await (await client.GetAsync("tool-valuations/liabilities")).Content.ReadAsStringAsync();

        var first = await (await client.PostAsJsonAsync(url, photos)).ReadAsync<PhotoComparisonDto>();
        var again = await (await client.PostAsJsonAsync(url, photos)).ReadAsync<PhotoComparisonDto>();
        var saved = await (await client.GetAsync(url)).ReadAsync<List<PhotoComparisonDto>>();

        // Порожня знахідка відкинута, впевненість — у межах 0–1.
        var finding = Assert.Single(first.Findings);
        Assert.Equal(("Тріщина біля патрона", "Crack near the chuck", 1.0), (finding.Uk, finding.En, finding.Confidence));
        Assert.True(first.Comparable);
        // Ті самі фото вдруге до ШІ не йдуть.
        Assert.Equal(1, gemini.Calls);
        Assert.Equal(first.Findings, again.Findings);
        Assert.Single(saved);
        // Модель має знати, який знімок «до», а який «після».
        Assert.True(gemini.Request!.IndexOf("BEFORE:", StringComparison.Ordinal)
                    < gemini.Request.IndexOf("AFTER:", StringComparison.Ordinal));
        Assert.Contains("inline_data", gemini.Request);
        Assert.Contains("findings", gemini.Request);
        Assert.Equal(before, await (await client.GetAsync("damage-reports")).Content.ReadAsStringAsync());
        Assert.Equal(debts, await (await client.GetAsync("tool-valuations/liabilities")).Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task A_short_overload_is_retried()
    {
        var gemini = new FakeGemini { Overloaded = 1 };
        await using var host = Host(gemini);
        var showcase = await ShowcaseTests.EnterAsync(await TestCompany.RegisterAsync(factory));
        var (client, url, photos) = await ReportAsync(host, showcase);

        var answer = await client.PostAsJsonAsync(url, photos);

        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        Assert.Equal(2, gemini.Calls);
    }

    [Fact]
    public async Task It_counts_towards_the_daily_limit()
    {
        var gemini = new FakeGemini();
        await using var host = Host(gemini);
        var company = await TestCompany.RegisterAsync(factory);
        var showcase = await ShowcaseTests.EnterAsync(company);
        var (client, url, photos) = await ReportAsync(host, showcase);
        await LimitAsync(client, 1);

        var used = await client.PostAsJsonAsync(url, photos);
        var refused = await client.PostAsJsonAsync(url, new ComparePhotosDto(photos.AfterSessionId, photos.BeforeSessionId));

        Assert.Equal(HttpStatusCode.OK, used.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, refused.StatusCode);
        Assert.Equal("comparison_limit_reached",
            (await refused.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
        Assert.Equal(1, gemini.Calls);
    }

    [Fact]
    public async Task Failure_costs_nothing_and_other_photos_are_refused()
    {
        var gemini = new FakeGemini { Text = null };
        await using var host = Host(gemini);
        var showcase = await ShowcaseTests.EnterAsync(await TestCompany.RegisterAsync(factory));
        var (client, url, photos) = await ReportAsync(host, showcase);

        var failed = await client.PostAsJsonAsync(url, photos);
        var saved = await (await client.GetAsync(url)).ReadAsync<List<PhotoComparisonDto>>();
        var foreign = await client.PostAsJsonAsync(url, photos with { AfterSessionId = Guid.NewGuid() });
        var same = await client.PostAsJsonAsync(url, photos with { AfterSessionId = photos.BeforeSessionId });

        Assert.Equal(HttpStatusCode.BadGateway, failed.StatusCode);
        Assert.Empty(saved);
        Assert.Equal(HttpStatusCode.BadRequest, foreign.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, same.StatusCode);
    }

    [Fact]
    public async Task Workers_and_other_companies_have_no_access()
    {
        var gemini = new FakeGemini();
        await using var host = Host(gemini);
        var company = await TestCompany.RegisterAsync(factory);
        var (_, url, photos) = await ReportAsync(host, await ShowcaseTests.EnterAsync(company));

        var worker = await (await ShowcaseTests.EnterAsync(company, "worker")).PostAsJsonAsync(url, photos);
        var real = await company.Client.PostAsJsonAsync(url, photos);
        var realList = await (await company.Client.GetAsync(url)).ReadAsync<List<PhotoComparisonDto>>();

        Assert.Equal(HttpStatusCode.Forbidden, worker.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, real.StatusCode);
        Assert.Empty(realList);
        Assert.Equal(0, gemini.Calls);
    }

    private async Task LimitAsync(HttpClient client, int limit)
    {
        var userId = new Domain.Models.Users.UserId(
            Guid.Parse(client.DefaultRequestHeaders.GetValues(ShowcaseAccess.Header).Single()));
        using var scope = factory.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<Application.Common.Interfaces.ITenantControl>().DisableIsolation();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var companyId = db.Users.Where(u => u.Id == userId).Select(u => u.CompanyId).Single();
        await scope.ServiceProvider.GetRequiredService<Application.Common.Interfaces.Repositories.IDetectionLimits>()
            .SetCompanyAsync(companyId, limit, CancellationToken.None);
    }
}
