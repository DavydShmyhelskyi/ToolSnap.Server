using System.Text.Json;
using System.Text.Json.Serialization;

namespace ToolSnap.Detection.Models
{
    // One detection candidate as returned by Gemini (names, not ids -
    // clients resolve them against the brand/model/tool-type dictionaries).
    public record DetectedToolCandidate(
        [property: JsonPropertyName("toolType")] string ToolType,
        [property: JsonPropertyName("brand")] string? Brand,
        [property: JsonPropertyName("model")] string? Model,
        [property: JsonPropertyName("confidence")] float Confidence,
        [property: JsonPropertyName("redFlagged")] bool RedFlagged,
        [property: JsonPropertyName("nickname")] string? Nickname = null);

    public record ToolDetectionResult(
        string RawJson,
        IReadOnlyList<DetectedToolCandidate> Detections)
    {
        private record DetectionEnvelope(
            [property: JsonPropertyName("detections")] List<DetectedToolCandidate>? Detections);

        private static readonly JsonSerializerOptions ParseOptions =
            new() { PropertyNameCaseInsensitive = true };

        // Gemini answers with a JSON document {"detections":[...]} (enforced by
        // responseSchema). Parses it once, server-side; falls back to an empty
        // list if the payload is not valid JSON.
        public static ToolDetectionResult FromGeminiText(string rawJson)
        {
            try
            {
                var envelope = JsonSerializer.Deserialize<DetectionEnvelope>(rawJson, ParseOptions);
                return new ToolDetectionResult(rawJson, envelope?.Detections ?? []);
            }
            catch (JsonException)
            {
                return new ToolDetectionResult(rawJson, []);
            }
        }
    }
}
