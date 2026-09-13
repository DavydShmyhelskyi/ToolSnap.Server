using Domain.Models.DetectedTools;

namespace Api.DTOs
{
    public record DetectedToolDto(
        Guid Id,
        Guid PhotoSessionId,
        Guid? ToolTypeId,
        Guid? BrandId,
        Guid? ModelId,
        string? SerialNumber,
        float Confidence,
        bool RedFlagged,
        string? TypeText = null,
        string? BrandText = null,
        string? ModelText = null,
        bool IsGenericModel = false)
    {
        public static DetectedToolDto FromDomain(DetectedTool detectedTool) =>
            new(
                detectedTool.Id.Value,
                detectedTool.PhotoSessionId.Value,
                // Тип і бренд - через модель (Include(d => d.Model)).
                detectedTool.Model?.ToolTypeId.Value,
                detectedTool.Model?.BrandId.Value,
                detectedTool.ModelId?.Value,
                detectedTool.SerialNumber,
                detectedTool.Confidence,
                detectedTool.RedFlagged,
                detectedTool.TypeText,
                detectedTool.BrandText,
                detectedTool.ModelText,
                // true = конкретну модель не розпізнано, взято заглушку типу
                detectedTool.Model?.IsGeneric ?? false);
    }

    public record CreateDetectedToolDto(
        Guid PhotoSessionId,
        Guid ToolTypeId,
        Guid? BrandId,
        Guid? ModelId,
        string? SerialNumber,
        float Confidence,
        bool RedFlagged,
        string? TypeText = null,
        string? BrandText = null,
        string? ModelText = null);

    public record CreateDetectedToolBatchItemDto(
        Guid PhotoSessionId,
        Guid ToolTypeId,
        Guid? BrandId,
        Guid? ModelId,
        string? SerialNumber,
        float Confidence,
        bool RedFlagged,
        string? TypeText = null,
        string? BrandText = null,
        string? ModelText = null);

    public record CreateDetectedToolsBatchDto(
        IReadOnlyList<CreateDetectedToolBatchItemDto> Items);
}