namespace Application.Common.Interfaces.Services;

/// <summary>Push про передачі інструмента й техніки.</summary>
public interface ITransferNotifications
{
    /// <summary>
    /// Ставить у чергу push за станом передачі: нова — отримувачу, прийнята чи відхилена —
    /// відправнику. Збій сповіщення саму передачу не скасовує.
    /// </summary>
    Task ToolAsync(Guid transferId, CancellationToken cancellationToken);

    Task VehicleAsync(Guid transferId, CancellationToken cancellationToken);

    /// <summary>Чи передача ще чекає відповіді (інакше push «вам передають» уже зайвий).</summary>
    Task<bool> IsPendingAsync(Guid transferId, bool vehicle, CancellationToken cancellationToken);
}
