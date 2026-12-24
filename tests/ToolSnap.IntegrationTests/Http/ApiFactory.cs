using ToolSnap.Detection;
using Application.Common.Interfaces.Services;
using Infrastructure.BackgroundJobs;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;
using Xunit;

namespace ToolSnap.IntegrationTests.Http;

/// <summary>
/// Справжній API у памʼяті поверх тестової бази. Фонова перевірка строків
/// вимкнена, а звернення до Gemini падають: платний виклик із тестів неможливий.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string AppDeveloperEmail = "appdeveloper@itest.local";

    public Task InitializeAsync() => TestDatabase.ReadyAsync();

    Task IAsyncLifetime.DisposeAsync() => DisposeAsync().AsTask();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Кожен тестовий сервер має власний пул. Вільні з'єднання типово живуть п'ять хвилин, і за повний прогін їх
        // набиралося більше за сотню, яку дозволяє Postgres: падали випадкові тести.
        var connection = new NpgsqlConnectionStringBuilder(TestDatabase.ConnectionString)
        { ConnectionIdleLifetime = 5, ConnectionPruningInterval = 1 };
        if (connection.Database != TestDatabase.Name)
            throw new InvalidOperationException("API-тести працюють лише з тестовою базою.");

        // Не Development: інакше підхопились би User Secrets із базою розробки.
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:DefaultConnection", connection.ConnectionString);
        builder.UseSetting("Jwt:Secret", "integration-tests-only-secret-0123456789-abcdefghij");
        builder.UseSetting("GeminiSettings:ApiKey", "no-real-key");
        builder.UseSetting("Encryption:Key", TestDatabase.EncryptionKey);
        builder.UseSetting("Encryption:LookupKey", TestDatabase.LookupKey);
        builder.UseSetting("Seed:DemoData", "false");
        // Підписку перевіряють окремі тести; решта працює з компаніями без оплати.
        builder.UseSetting("Subscription:Enforce", "false");
        // Решта тестів входять у панель паролем; вхід за кодом перевіряє окремий тест.
        builder.UseSetting("AdminLogin:AllowPassword", "true");
        // Усі тести йдуть з однієї «адреси»; самі обмеження перевіряє окремий тест.
        builder.UseSetting("RateLimits:LoginPerMinute", "100000");
        // Блокування за невдачами не має залежати від порядку тестів.
        builder.UseSetting("Login:MaxFailures", "100000");
        builder.UseSetting("Login:MaxFailuresPerLogin", "100000");
        builder.UseSetting("RateLimits:RegisterPerHour", "100000");
        builder.UseSetting("Seed:AppDeveloperEmail", AppDeveloperEmail);
        builder.UseSetting("Seed:AppDeveloperPassword", TestCompany.Password);

        builder.ConfigureTestServices(services =>
        {
            // Перевірку строків і розсилку тести запускають самі (RunAsync), щоб фоновий прохід
            // не захопив записи черги посеред тесту. Без прапорця BackgroundJobs:InProcess
            // розсилка може бути не зареєстрована — тоді прибирати нічого.
            foreach (var job in services.Where(d => d.ServiceType == typeof(IHostedService)
                         && (d.ImplementationType == typeof(DeadlineCheckerJob)
                             || d.ImplementationType == typeof(NotificationDispatcherJob)
                             || d.ImplementationType == typeof(DetectionJobProcessor)
                             || d.ImplementationType == typeof(Api.Services.PhotoCheckJob))).ToList())
                services.Remove(job);

            services.AddHttpClient<GeminiService>()
                .ConfigurePrimaryHttpMessageHandler(() => new RefusingHandler());
        });
    }

    private sealed class RefusingHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
            => throw new HttpRequestException("Тести не звертаються до зовнішніх служб.");
    }
}

/// <summary>Один екземпляр API на всі класи API-тестів.</summary>
[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<ApiFactory>
{
    public const string Name = "api";
}
