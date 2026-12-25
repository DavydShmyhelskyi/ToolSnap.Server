using Domain.Models.ToolLiabilities;
using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Services;

internal static class DamageReportLinks
{
    /// <summary>
    /// Запис знову означає «інструмент на руках», і наступне пошкодження займе саме його. Репорт про попереднє пошкодження
    /// інакше змінив би чужий борг.
    /// </summary>
    public static async Task ReleaseAsync(ApplicationDbContext context, ToolLiabilityId record, CancellationToken cancellationToken)
    {
        var id = record.Value;
        foreach (var report in await context.DamageReports.Where(r => r.LiabilityId == id).ToListAsync(cancellationToken))
            report.LiabilityId = null;
    }
}
