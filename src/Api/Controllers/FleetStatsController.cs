using Api.DTOs;
using Application.Common.Interfaces.Queries;
using Domain.Models.Vehicles;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers
{
    /// <summary>
    /// Зведення по автопарку для дашборда адмін-панелі: рахується на сервері,
    /// щоб панель не тягнула всі списки заради чотирьох чисел.
    /// </summary>
    [ApiController]
    [Route("fleet-stats")]
    public class FleetStatsController(
        IVehicleQueries vehicleQueries,
        IVehicleOperationQueries operationQueries) : ControllerBase
    {
        [HttpGet]
        [Authorize(Policy = Api.Security.Policies.CompanyAdmin)]
        [ProducesResponseType(typeof(VehicleFleetStatsDto), StatusCodes.Status200OK)]
        public async Task<ActionResult<VehicleFleetStatsDto>> Get(CancellationToken cancellationToken)
        {
            var vehicles = await vehicleQueries.GetAllAsync(cancellationToken);
            var documents = await operationQueries.GetDocumentsAsync(cancellationToken);
            var maintenance = await operationQueries.GetMaintenanceAsync(cancellationToken);

            var monthStart = new DateTime(DateTime.UtcNow.Year, DateTime.UtcNow.Month, 1, 0, 0, 0, DateTimeKind.Utc);
            var soon = DateTime.UtcNow.AddDays(30);
            var fuel = await operationQueries.GetFuelCostsAsync(monthStart.AddMonths(-5), cancellationToken);

            return Ok(new VehicleFleetStatsDto(
                TotalVehicles: vehicles.Count,
                AssignedVehicles: await operationQueries.CountOpenAssignmentsAsync(cancellationToken),
                OverdueAssignments: await operationQueries.CountOverdueAssignmentsAsync(cancellationToken),
                FleetValue: vehicles.Sum(v => v.Price),
                PendingFuelLogs: await operationQueries.CountPendingFuelLogsAsync(cancellationToken),
                FuelCostThisMonth: fuel
                    .Where(f => f.At >= monthStart)
                    .Sum(f => f.Amount),
                ExpiringDocuments: documents
                    .GroupBy(d => (d.VehicleId, d.VehicleDocumentTypeId))
                    // Поновлений документ — новий запис: старий уже не «закінчується».
                    .Select(g => g.MaxBy(d => d.ValidTo ?? DateTime.MaxValue)!)
                    .Count(d => d.ValidTo != null && d.ValidTo <= soon),
                MaintenanceDueSoon: maintenance
                    .GroupBy(m => (m.VehicleId, m.Kind)).Select(g => g.MaxBy(m => m.PerformedAt)!)
                    .Count(m => m.NextDueAt != null && m.NextDueAt <= soon),
                // Пів року разом із поточним; місяць без заправок лишається нулем, а не зникає.
                FuelByMonth: Enumerable.Range(0, 6).Select(i => monthStart.AddMonths(i - 5)).Select(from =>
                    new FuelMonthDto(DateOnly.FromDateTime(from), fuel
                        .Where(f => f.At >= from && f.At < from.AddMonths(1))
                        .Sum(f => f.Amount))).ToList()));
        }
    }
}
