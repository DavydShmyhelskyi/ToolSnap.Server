using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace ToolSnap.Workers.Common;

/// <summary>
/// База доступна, і схема не старша за код: міграції робить лише API, тож сервіс чекає,
/// поки API їх застосує.
/// </summary>
public sealed class DatabaseReadyCheck(IServiceScopeFactory scopeFactory) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            if (!await db.Database.CanConnectAsync(cancellationToken))
                return HealthCheckResult.Unhealthy("База недоступна.");

            var pending = (await db.Database.GetPendingMigrationsAsync(cancellationToken)).Count();
            return pending == 0
                ? HealthCheckResult.Healthy()
                : HealthCheckResult.Unhealthy($"Схема бази застаріла: не застосовано міграцій — {pending}.");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Без тексту винятку: у ньому може бути рядок підключення.
            return HealthCheckResult.Unhealthy($"База недоступна ({ex.GetType().Name}).");
        }
    }
}
