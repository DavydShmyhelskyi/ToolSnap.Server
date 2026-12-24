using System.Collections.Concurrent;
using Api.Modules;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace ToolSnap.IntegrationTests.Http;

/// <summary>Кожна відповідь має номер запиту, і за ним у журналі є один рядок без персональних даних.</summary>
[Collection(ApiCollection.Name)]
public class RequestLoggingTests(ApiFactory factory)
{
    [Fact]
    public async Task A_given_simple_number_is_kept_and_a_strange_one_is_replaced()
    {
        var client = factory.CreateClient();

        Assert.Equal("proxy-12345678", await SendAsync(client, "proxy-12345678"));

        var replaced = await SendAsync(client, "bad value {\"a\":1}");
        Assert.Matches("^[0-9a-f]{32}$", replaced);
        Assert.NotEqual(replaced, await SendAsync(client, null));
    }

    [Fact]
    public async Task The_log_line_has_the_number_route_and_status_but_no_query_or_token()
    {
        var logs = new Recorder();
        using var app = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(
            services => services.AddSingleton<ILoggerProvider>(logs)));
        var client = app.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", "secret-token-value");

        await SendAsync(client, "request-under-test", $"/tools/{Guid.NewGuid()}?email=someone@example.com");

        var line = Assert.Single(logs.Lines, l => l.Contains("request-under-test"));
        Assert.Contains("GET", line);
        Assert.Contains("-> 401", line);
        Assert.DoesNotContain("someone@example.com", line);
        Assert.DoesNotContain("secret-token-value", line);
    }

    private static async Task<string> SendAsync(HttpClient client, string? id, string path = "/health/live")
    {
        var request = new HttpRequestMessage(HttpMethod.Get, path);
        if (id is not null) request.Headers.TryAddWithoutValidation(RequestLogging.Header, id);
        var response = await client.SendAsync(request);
        return Assert.Single(response.Headers.GetValues(RequestLogging.Header));
    }

    /// <summary>Складає рядки журналу запитів разом із полями області.</summary>
    private sealed class Recorder : ILoggerProvider, ISupportExternalScope
    {
        private IExternalScopeProvider _scopes = new LoggerExternalScopeProvider();
        public ConcurrentQueue<string> Lines { get; } = new();

        public ILogger CreateLogger(string category) => new Entry(this, category);
        public void SetScopeProvider(IExternalScopeProvider provider) => _scopes = provider;
        public void Dispose() { }

        private sealed class Entry(Recorder owner, string category) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => owner._scopes.Push(state);
            public bool IsEnabled(LogLevel level) => category == "Api.Requests";

            public void Log<TState>(LogLevel level, EventId id, TState state, Exception? exception,
                Func<TState, Exception?, string> formatter)
            {
                if (!IsEnabled(level)) return;
                var fields = "";
                owner._scopes.ForEachScope((scope, _) =>
                {
                    if (scope is IEnumerable<KeyValuePair<string, object>> pairs)
                        fields += string.Join(' ', pairs.Select(p => $"{p.Key}={p.Value}"));
                }, 0);
                owner.Lines.Enqueue($"{fields} {formatter(state, exception)}");
            }
        }
    }
}
