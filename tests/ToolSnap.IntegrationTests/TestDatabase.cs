using Infrastructure.Persistence;
using Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;

namespace ToolSnap.IntegrationTests;

/// <summary>
/// Окрема база для тестів — <c>toolsnap_test</c>, у базу розробки тести не пишуть.
/// Адреса сервера й обліковий запис беруться зі змінної середовища
/// <c>TOOLSNAP_TEST_CONNECTION</c> або з User Secrets проєкту Api
/// (<c>ConnectionStrings:DefaultConnection</c>), а назва бази завжди замінюється.
/// Під час першого звернення база створюється, мігрується й отримує довідники.
/// </summary>
internal static class TestDatabase
{
    public const string Name = "toolsnap_test";

    // Ключі лише для тестової бази, тому відкрито лежать у коді тестів.
    public static readonly string EncryptionKey = Convert.ToBase64String(new byte[32]);
    public static readonly string LookupKey = Convert.ToBase64String(Enumerable.Repeat((byte)1, 32).ToArray());

    public static readonly PersonalDataProtector Protector = new(
        Convert.FromBase64String(EncryptionKey), Convert.FromBase64String(LookupKey));

    private static readonly Lazy<string> Connection = new(() =>
        new NpgsqlConnectionStringBuilder(ResolveServer()) { Database = Name }.ConnectionString);

    private static readonly Lazy<Task> Preparation = new(PrepareAsync);

    /// <summary>Рядок підключення без звернення до бази.</summary>
    public static string ConnectionString => Connection.Value;

    /// <summary>Рядок підключення до вже створеної та мігрованої бази.</summary>
    public static async Task<string> ReadyAsync()
    {
        await Preparation.Value;
        return ConnectionString;
    }

    private static async Task PrepareAsync()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(ConnectionString)
            .UseSnakeCaseNamingConvention()
            .Options;

        // Компанію з адміністратором тести створюють самі, але ініціалізатор
        // додає її в порожню базу — пароль лише для тестової бази.
        var seed = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Seed:AdminEmail"] = "seed-admin@itest.local",
                ["Seed:AdminPassword"] = $"seed-{Guid.NewGuid():N}",
                ["Seed:CompanyName"] = "itest seed company"
            })
            .Build();

        await using var context = new ApplicationDbContext(options, new SchemaConsistencyTests.StubTenant(), Protector);
        await new ApplicationDbContextInitialiser(
                NullLogger<ApplicationDbContextInitialiser>.Instance, context, seed)
            .InitialiseAsync();
    }

    private static string ResolveServer()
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
