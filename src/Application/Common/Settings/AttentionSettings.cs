namespace Application.Common.Settings;

/// <summary>Пороги позначок «потребує уваги» (секція <c>Attention</c>).</summary>
public class AttentionSettings
{
    public const string SectionName = "Attention";

    /// <summary>Нижче цієї впевненості Gemini у моделі — оранжева позначка.</summary>
    public double ConfidenceThreshold { get; set; } = 0.7;

    /// <summary>Від цієї впевненості нове пошкодження на фото — привід сповістити адміністратора.</summary>
    public double DamageConfidence { get; set; } = 0.6;

    public double MaxDistanceMeters { get; set; } = 50;

    public int TimeGapHours { get; set; } = 24;
}
