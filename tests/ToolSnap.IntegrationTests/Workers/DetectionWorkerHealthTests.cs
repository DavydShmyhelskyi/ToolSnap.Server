using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Xunit;
using DetectionProgram = ToolSnap.Detection.Worker.Program;

namespace ToolSnap.IntegrationTests.Workers;

/// <summary>Крок 5: сервіс розпізнавання готовий, лише коли є база, ключ Gemini і тека фото.</summary>
public class DetectionWorkerHealthTests : IAsyncLifetime
{
    public Task InitializeAsync() => TestDatabase.ReadyAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    private static WebApplicationFactory<DetectionProgram> Worker(string geminiKey, string uploads)
        => new WebApplicationFactory<DetectionProgram>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting("ConnectionStrings:DefaultConnection", TestDatabase.ConnectionString);
            builder.UseSetting("Encryption:Key", TestDatabase.EncryptionKey);
            builder.UseSetting("GeminiSettings:ApiKey", geminiKey);
            builder.UseSetting("FileStorage:Root", uploads);
            // Обробку черги не запускаємо: вона брала б завдання спільної тестової бази.
            builder.ConfigureTestServices(services =>
            {
                foreach (var hosted in services.Where(d => d.ServiceType == typeof(IHostedService)).ToList())
                    services.Remove(hosted);
            });
        });

    [Fact]
    public async Task Ready_needs_gemini_key_and_readable_uploads()
    {
        var uploads = Directory.CreateTempSubdirectory("toolsnap-uploads-").FullName;
        try
        {
            await using var ready = Worker("test-key", uploads);
            await using var noKey = Worker("", uploads);
            await using var noFolder = Worker("test-key", Path.Combine(uploads, "missing"));

            var ok = await ready.CreateClient().GetAsync("/health/ready");
            var withoutKey = await noKey.CreateClient().GetAsync("/health/ready");
            var withoutFolder = await noFolder.CreateClient().GetAsync("/health/ready");
            var live = await noKey.CreateClient().GetAsync("/health/live");

            Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
            Assert.Equal(HttpStatusCode.ServiceUnavailable, withoutKey.StatusCode);
            Assert.DoesNotContain("test-key", await withoutKey.Content.ReadAsStringAsync());
            Assert.Equal(HttpStatusCode.ServiceUnavailable, withoutFolder.StatusCode);
            Assert.Equal(HttpStatusCode.OK, live.StatusCode);
        }
        finally
        {
            Directory.Delete(uploads, recursive: true);
        }
    }
}
