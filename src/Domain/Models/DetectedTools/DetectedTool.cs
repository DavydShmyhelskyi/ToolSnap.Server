using Domain.Models.PhotoSessions;
using Domain.Models.ToolInfo;

namespace Domain.Models.DetectedTools
{
    public class DetectedTool
    {
        public DetectedToolId Id { get; }
        // company_id прибрано: компанія виводиться через PhotoSession.CompanyId (3НФ).
        public PhotoSessionId PhotoSessionId { get; init; }

        // Результат резолву: тип і бренд розпізнаного читаються через Model.
        // NULL лише тоді, коли не вдалось визначити навіть тип інструмента.
        public ModelId? ModelId { get; private set; }

        // Сира відповідь Gemini — текст, а не FK: інакше detected_tools->tool_types
        // дублював би шлях detected_tools->models->tool_types.
        public string? TypeText { get; init; }
        public string? BrandText { get; init; }
        public string? ModelText { get; init; }

        public string? SerialNumber { get; init; }
        public float Confidence { get; init; }
        public bool RedFlagged { get; init; }

        // navigation properties
        public PhotoSession? PhotoSession { get; init; }
        public Model? Model { get; init; }

        // Зручні проєкції для DTO (потребують Include(d => d.Model)).
        public ToolTypeId? ToolTypeId => Model?.ToolTypeId;
        public BrandId? BrandId => Model?.BrandId;

        private DetectedTool(
            DetectedToolId id,
            PhotoSessionId photoSessionId,
            ModelId? modelId,
            string? typeText,
            string? brandText,
            string? modelText,
            string? serialNumber,
            float confidence,
            bool redFlagged)
        {
            Id = id;
            PhotoSessionId = photoSessionId;
            ModelId = modelId;
            TypeText = typeText;
            BrandText = brandText;
            ModelText = modelText;
            SerialNumber = serialNumber;
            Confidence = confidence;
            RedFlagged = redFlagged;
        }

        public static DetectedTool New(
            PhotoSessionId photoSessionId,
            ModelId? modelId,
            string? typeText,
            string? brandText,
            string? modelText,
            string? serialNumber,
            float confidence,
            bool redFlagged)
        {
            return new DetectedTool(
                DetectedToolId.New(),
                photoSessionId,
                modelId,
                typeText,
                brandText,
                modelText,
                serialNumber,
                confidence,
                redFlagged);
        }
    }
}
