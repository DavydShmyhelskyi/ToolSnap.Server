using System.Net;
using Xunit;

namespace ToolSnap.IntegrationTests.Http;

/// <summary>Крок 3: API відповідає на health-маршрути без токена (healthcheck у compose).</summary>
[Collection(ApiCollection.Name)]
public class HealthTests(ApiFactory factory)
{
    [Theory]
    [InlineData("/health/live")]
    [InlineData("/health/ready")]
    public async Task Health_endpoints_answer_without_token(string path)
    {
        var response = await factory.CreateClient().GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Probe_flag_is_ignored_without_it_and_fails_on_dead_url()
    {
        Assert.Null(await Api.Modules.HealthModule.TryRunHealthProbeAsync([]));
        Assert.Equal(1, await Api.Modules.HealthModule.TryRunHealthProbeAsync(
            ["--health-check", "http://127.0.0.1:1/health/ready"]));
    }
}
