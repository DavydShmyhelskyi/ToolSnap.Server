using Application.Common.Interfaces.Services;
using Domain.Models.Roles;
using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
namespace Api.Modules
{
    public static class DbModule
    {
        public static async Task InitialiseDatabaseAsync(this WebApplication app)
        {
            using var scope = app.Services.CreateScope();
            var initialiser = scope.ServiceProvider.GetRequiredService<ApplicationDbContextInitialiser>();
            await initialiser.InitialiseAsync();

            // Приклади для показу живуть лише в окремій презентації (docs/showcase.md): з прапорцем
            // Seed:DemoData вона готова одразу, без нього з'явиться, коли її вперше ввімкнуть.
            if (!app.Configuration.GetValue("Seed:DemoData", false)) return;
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            // Показує лише розробник застосунку, тому презентація належить його службовій компанії.
            var developer = await db.Users.IgnoreQueryFilters().AsNoTracking()
                .Where(u => u.IsActive && u.Role!.Title == RoleNames.AppDeveloper)
                .OrderBy(u => u.CreatedAt)
                .FirstOrDefaultAsync();
            if (developer is not null)
                await scope.ServiceProvider.GetRequiredService<IShowcase>().EnsureAsync(developer.CompanyId, default);
        }
    }
}