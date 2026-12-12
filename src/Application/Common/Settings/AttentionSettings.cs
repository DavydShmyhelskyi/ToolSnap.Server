namespace Application.Common.Settings;

/// <summary>Пороги позначок «потребує уваги» (секція <c>Attention</c>).</summary>
public class AttentionSettings
{
    public const string SectionName = "Attention";

    /// <summary>Нижче цієї впевненості Gemini у моделі — оранжева позначка.</summary>
    public double ConfidenceThreshold { get; set; } = 0.7;

    public double MaxDistanceMeters { get; set; } = 50;

    public int TimeGapHours { get; set; } = 24;
}
