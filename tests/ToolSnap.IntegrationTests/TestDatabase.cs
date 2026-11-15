using Microsoft.Extensions.Configuration;

namespace ToolSnap.IntegrationTests;

/// <summary>
/// Рядок підключення до бази для тестів. У коді його немає: береться зі змінної
/// середовища <c>TOOLSNAP_TEST_CONNECTION</c> або з User Secrets проєкту Api
/// (<c>ConnectionStrings:DefaultConnection</c>) — тих самих, з якими працює API.
/// </summary>
internal static class TestDatabase
{
    private static readonly Lazy<string> Lazy = new(Resolve);

    public static string ConnectionString => Lazy.Value;

    private static string Resolve()
    {
        var fromEnvironment = Environment.GetEnvironmentVariable("TOOLSNAP_TEST_CONNECTION");
        if (!string.IsNullOrWhiteSpace(fromEnvironment))
            return fromEnvironment;

        var configuration = new ConfigurationBuilder()
            .AddUserSecrets(typeof(Program).Assembly, optional: true)
            .Build();

        var fromSecrets = configuration.GetConnectionString("DefaultConnection");
        if (!string.IsNullOrWhiteSpace(fromSecrets))
            return fromSecrets;

        throw new InvalidOperationException(
            "Не задано рядок підключення до бази для тестів. Виконайте в теці ToolSnap: " +
            "dotnet user-secrets set \"ConnectionStrings:DefaultConnection\" \"<рядок підключення>\" --project src/Api " +
            "або задайте змінну середовища TOOLSNAP_TEST_CONNECTION. Докладніше — README, розділ «Секрети для розробки».");
    }
}
