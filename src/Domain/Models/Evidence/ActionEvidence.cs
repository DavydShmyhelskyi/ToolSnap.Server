namespace Domain.Models.Evidence;

/// <summary>До чого прив'язано доказ і позначку.</summary>
public static class AttentionSubjects
{
    public const string ToolAssignment = "tool_assignment";
    public const string ToolTransfer = "tool_transfer";
    public const string VehicleAssignment = "vehicle_assignment";
    public const string VehicleTransfer = "vehicle_transfer";
    public const string FuelLog = "fuel_log";
    public const string DamageReport = "damage_report";

    public static readonly IReadOnlyList<string> All = [ToolAssignment, ToolTransfer, VehicleAssignment, VehicleTransfer, FuelLog, DamageReport];
}

public static class EvidenceActions
{
    public const string Take = "take";
    public const string Return = "return";
    public const string Accept = "accept";
    public const string Decide = "decide";
}

public static class AttentionCodes
{
    public const string FromPanel = "from_panel";
    public const string LowQuality = "low_quality";
    public const string FarFromLocation = "far_from_location";
    public const string NoLocation = "no_location";
    public const string MockLocation = "mock_location";
    public const string TimeGap = "time_gap";
    public const string Manual = "manual";
    public const string WrongTool = "wrong_tool";
    public const string WrongModel = "wrong_model";
    public const string UnsureModel = "unsure_model";
    public const string NotVerified = "not_verified";
    public const string VerifyPending = "verify_pending";
    public const string NicknameMismatch = "nickname_mismatch";

    /// <summary>Адміністратор сам вирішив щодо себе: своя заправка чи свій репорт. У малій компанії іншого може не бути.</summary>
    public const string SelfApproved = "self_approved";

    /// <summary>Узяли техніку, яка в ремонті; деталі — причина.</summary>
    public const string VehicleInRepair = "vehicle_in_repair";

    /// <summary>Узяли техніку, яка на ТО; деталі — причина.</summary>
    public const string VehicleInService = "vehicle_in_service";
}

public static class AttentionSeverities
{
    public const string Red = "red";
    public const string Orange = "orange";
    public const string Yellow = "yellow";
    public const string Gray = "gray";

    public static string Of(string code) => code switch
    {
        AttentionCodes.WrongTool or AttentionCodes.WrongModel or AttentionCodes.MockLocation => Red,
        AttentionCodes.UnsureModel or AttentionCodes.FarFromLocation or AttentionCodes.NoLocation
            or AttentionCodes.TimeGap or AttentionCodes.LowQuality or AttentionCodes.VehicleInRepair
            or AttentionCodes.VehicleInService => Orange,
        AttentionCodes.NicknameMismatch => Yellow,
        _ => Gray
    };
}

/// <summary>Факти однієї дії з телефона чи панелі: коли, де, чиї фото.</summary>
public class ActionEvidence : ITenantOwned
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid CompanyId { get; set; }
    public required string SubjectType { get; init; }
    public required Guid SubjectId { get; init; }
    public required string Action { get; init; }
    public required Guid UserId { get; init; }
    public Guid? PhotoSessionId { get; init; }

    /// <summary>Час на телефоні в мить дії.</summary>
    public DateTime? ClientAt { get; init; }

    /// <summary>Коли дію отримав сервер.</summary>
    public DateTime ReceivedAt { get; init; } = DateTime.UtcNow;

    public double? Latitude { get; init; }
    public double? Longitude { get; init; }
    public double? DistanceMeters { get; init; }

    /// <summary>Пробіг або мотогодини, введені працівником.</summary>
    public decimal? UsageValue { get; init; }

    /// <summary>Модель вибраного інструмента — для звірки, коли розпізнавання ще не готове.</summary>
    public Guid? ChosenModelId { get; init; }

    public Guid? DetectedToolId { get; init; }

    /// <summary>Кличка вибраного інструмента на момент дії — щоб звірити з розпізнаною.</summary>
    public string? ChosenNickname { get; init; }
}

/// <summary>
/// Позначка «потребує уваги». Дію вона не забороняє: адміністратор переглядає й натискає
/// «Перевірено», після чого позначка зникає зі списку, але лишається в картці.
/// </summary>
public class AttentionFlag : ITenantOwned
{
    public static AttentionFlag SelfApproved(string subjectType, Guid subjectId) => new()
    {
        SubjectType = subjectType,
        SubjectId = subjectId,
        Action = EvidenceActions.Decide,
        Code = AttentionCodes.SelfApproved,
        Severity = AttentionSeverities.Of(AttentionCodes.SelfApproved)
    };

    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid CompanyId { get; set; }
    public required string SubjectType { get; init; }
    public required Guid SubjectId { get; init; }
    public required string Action { get; init; }
    public required string Code { get; set; }
    public required string Severity { get; set; }

    /// <summary>Параметр тексту: метри відстані, розпізнана модель тощо.</summary>
    public string? Details { get; set; }

    public DateTime CreatedAt { get; init; } = DateTime.UtcNow;
    public DateTime? ReviewedAt { get; private set; }
    public Guid? ReviewedByUserId { get; private set; }
    public string? ReviewComment { get; private set; }

    public void Review(Guid userId, string? comment)
    {
        ReviewedAt = DateTime.UtcNow;
        ReviewedByUserId = userId;
        ReviewComment = string.IsNullOrWhiteSpace(comment) ? null : comment.Trim();
    }
}
