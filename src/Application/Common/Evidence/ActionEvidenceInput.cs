namespace Application.Common.Evidence;

/// <summary>
/// Те, що клієнт додає до дії: чиї фото, де й коли. <c>null</c> замість усього запису —
/// внутрішній виклик сервера (реєстрація інструмента), перевірки не потрібні.
/// </summary>
public record ActionEvidenceInput
{
    public required Guid ActorId { get; init; }

    /// <summary>Оформлення з панелі (власник чи адміністратор на прямому маршруті): фото не обов'язкове.</summary>
    public bool AllowWithoutPhoto { get; init; }

    /// <summary>Фотосесія для техніки та передач; для інструмента — сесія розпізнаного запису.</summary>
    public Guid? PhotoSessionId { get; init; }

    public double? Latitude { get; init; }
    public double? Longitude { get; init; }
    public bool Mocked { get; init; }
    public bool Manual { get; init; }
    public bool LowQuality { get; init; }
    public DateTime? ClientAt { get; init; }

    /// <summary>Пробіг або мотогодини.</summary>
    public decimal? Usage { get; init; }
}
