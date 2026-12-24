namespace Application.Common.Interfaces.Services;

/// <summary>Чи можна брати техніку зараз: статус, який поставив адміністратор.</summary>
/// <param name="Mark"><c>service</c>, <c>repair</c> або <c>written_off</c>.</param>
/// <param name="Reason">Опис із невирішеного репорту про пошкодження; <c>null</c> — причину не вказано.</param>
public record VehicleCondition(string Mark, string? Reason)
{
    public bool WrittenOff => Mark == Domain.Models.SystemEntries.VehicleWrittenOff;
}

public interface IVehicleCondition
{
    /// <returns><c>null</c> — техніка без позначки.</returns>
    Task<VehicleCondition?> OfAsync(Guid vehicleId, CancellationToken cancellationToken);

    /// <summary>
    /// Техніку в ремонті чи на ТО взяли або прийняли: позначка «потребує уваги» й push адміністрації
    /// (крім того, хто взяв). Дію це не скасовує.
    /// </summary>
    /// <param name="subjectType">Тип запису з <c>AttentionSubjects</c>: закріплення або передача.</param>
    Task ReportTakenAsync(Guid vehicleId, VehicleCondition condition, Guid takerId, string subjectType,
        Guid subjectId, string action, CancellationToken cancellationToken);
}
