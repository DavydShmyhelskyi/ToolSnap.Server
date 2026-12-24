using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Api.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace ToolSnap.IntegrationTests.Http;

/// <summary>
/// Хто може викликати кожен маршрут. Перелік — у <c>RouteAccess.tsv</c>: новий маршрут без рядка в ньому
/// або зі зміненим правом зупиняє збірку, доки доступ не вирішено свідомо.
/// </summary>
[Collection(ApiCollection.Name)]
public partial class RouteAccessTests(ApiFactory factory)
{
    private const string Anonymous = "без входу", Anyone = "будь-хто", Admin = "адміністрація", Owner = "власник компанії",
        Dictionary = "довідники", Developer = "розробник";

    private sealed record Route(string Method, string Path, string Access);

    [GeneratedRegex(@"\{(\w+)[^}]*\}")]
    private static partial Regex Parameter();

    private List<Route> Actual() => factory.Services.GetServices<EndpointDataSource>()
        .SelectMany(source => source.Endpoints).OfType<RouteEndpoint>()
        .SelectMany(e => (e.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? [])
            .Select(method => new Route(method, Parameter().Replace(e.RoutePattern.RawText!.Trim('/'), "{$1}"), AccessOf(e))))
        .Where(r => !r.Path.StartsWith("health", StringComparison.Ordinal))
        .Distinct().ToList();

    private static string AccessOf(RouteEndpoint endpoint)
    {
        if (endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null) return Anonymous;
        var rules = endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>();
        if (rules.Count == 0) return "НЕ ЗАХИЩЕНО";
        var policies = rules.Select(r => r.Policy).ToHashSet();
        return policies.Contains(Policies.AppDeveloper) ? Developer
            : policies.Contains(Policies.CompanyOwner) ? Owner
            : policies.Contains(Policies.CompanyAdmin) ? Admin
            : policies.Contains(Policies.DictionaryEditor) ? Dictionary : Anyone;
    }

    private static List<Route> Expected()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !Directory.Exists(Path.Combine(folder.FullName, "src", "Api")))
            folder = folder.Parent;
        return File.ReadAllLines(Path.Combine(folder!.FullName, "tests", "ToolSnap.IntegrationTests", "Http",
                "RouteAccess.tsv")).Where(l => l.Length > 0).Select(l => l.Split('\t'))
            .Select(p => new Route(p[0], p[1], p[2])).ToList();
    }

    [Fact]
    public void Every_route_has_a_decided_access()
    {
        var (actual, expected) = (Actual(), Expected());
        var wrong = actual.Except(expected).Select(r => $"немає в переліку: {r.Method}\t{r.Path}\t{r.Access}")
            .Concat(expected.Except(actual).Select(r => $"у переліку, але не так: {r.Method}\t{r.Path}\t{r.Access}"))
            .Order().ToList();

        Assert.True(wrong.Count == 0, string.Join(Environment.NewLine, wrong));
    }

    [Fact]
    public async Task The_server_really_refuses_everyone_else()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var (_, admin) = await company.AddUserAsync("admin");
        var (workerUser, worker) = await company.AddUserAsync("worker");
        var developer = await company.LoginAsync(ApiFactory.AppDeveloperEmail);
        var callers = new (string Name, HttpClient Client, string[] Allowed)[]
        {
            ("без токена", factory.CreateClient(), []),
            ("працівник", worker, [Anyone]),
            ("адміністратор", admin, [Anyone, Admin, Dictionary]),
            ("власник компанії", company.Client, [Anyone, Admin, Dictionary, Owner]),
            ("розробник", developer, [Developer, Dictionary])
        };

        var wrong = new List<string>();
        foreach (var route in Expected().Where(r => r.Access != Anonymous))
            foreach (var (name, client, allowed) in callers)
            {
                // Дозволені зміни не викликаємо (вихід, видалення); їх правильність перевіряють інші тести.
                if (allowed.Contains(route.Access) && route.Method != "GET") continue;
                // Чого розробник не бачить серед відкритих кожному маршрутів, перевіряє DeveloperAccessTests.
                if (name == "розробник" && route.Access == Anyone) continue;
                // Чужу зміну пошти не бачить ніхто, навіть власник компанії; свою перевіряє EmailChangeTests.
                if (route.Path == "users/{id}/email-change") continue;

                var response = await client.SendAsync(new HttpRequestMessage(new HttpMethod(route.Method),
                    // Дані за працівником кожен бачить лише свої.
                    Parameter().Replace(route.Path.Replace("{userId}", workerUser.Id.ToString()), Guid.Empty.ToString()))
                {
                    Content = route.Method == "GET" ? null : new StringContent("{}", Encoding.UTF8, "application/json")
                });
                // 415 — маршрут із файлом відхиляє JSON ще до вибору дії, тобто теж нічого не робить.
                var fine = allowed.Contains(route.Access)
                    ? response.StatusCode is not (HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
                    : response.StatusCode == (client.DefaultRequestHeaders.Authorization is null
                          ? HttpStatusCode.Unauthorized : HttpStatusCode.Forbidden)
                      || response.StatusCode == HttpStatusCode.UnsupportedMediaType;
                if (!fine) wrong.Add($"{name}: {route.Method} {route.Path} ({route.Access}) -> {(int)response.StatusCode}");
            }

        Assert.True(wrong.Count == 0, string.Join(Environment.NewLine, wrong));
    }
}
