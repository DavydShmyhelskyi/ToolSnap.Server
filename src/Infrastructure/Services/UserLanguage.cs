using Application.Common.Interfaces.Services;
using Domain.Models.Localization;
using Domain.Models.Users;
using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Services;

public class UserLanguage(ApplicationDbContext context) : IUserLanguage
{
    public async Task<string> OfAsync(UserId userId, CancellationToken cancellationToken)
    {
        // Службові задачі знають лише ідентифікатор отримувача.
        var found = await context.Users.IgnoreQueryFilters().AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new
            {
                u.LanguageCode,
                Company = context.Companies.Where(c => c.Id == u.CompanyId).Select(c => c.LanguageCode).FirstOrDefault()
            })
            .FirstOrDefaultAsync(cancellationToken);
        return found?.LanguageCode ?? found?.Company ?? LanguageCodes.Ukrainian;
    }
}
