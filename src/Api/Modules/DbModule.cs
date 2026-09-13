using Infrastructure.Persistence;
namespace Api.Modules
{
    public static class DbModule
    {
        public static async Task InitialiseDatabaseAsync(this WebApplication app)
        {
            using var scope = app.Services.CreateScope();
            var initialiser = scope.ServiceProvider.GetRequiredService<ApplicationDbContextInitialiser>();
            await initialiser.InitialiseAsync();

            // Демонстраційні дані — окремо від обов'язкових довідників,
            // вмикаються прапорцем Seed:DemoData у конфігурації.
            var demoSeeder = scope.ServiceProvider.GetRequiredService<DemoDataSeeder>();
            await demoSeeder.SeedAsync();
        }
    }
}