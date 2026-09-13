using Domain.Models.ToolInfo;

namespace Api.DTOs
{
    public record ModelDto(
        Guid Id,
        string Title,
        Guid BrandId,
        Guid ToolTypeId,
        Guid? ToolSubtypeId,
        bool IsGeneric)
    {
        public static ModelDto FromDomain(Model model) =>
            new(
                model.Id.Value,
                model.Title,
                model.BrandId.Value,
                model.ToolTypeId.Value,
                model.ToolSubtypeId?.Value,
                model.IsGeneric);
    }

    // Підтип необов'язковий: службові (generic) моделі його не мають.
    public record CreateModelDto(
        string Title,
        Guid BrandId,
        Guid ToolTypeId,
        Guid? ToolSubtypeId = null);

    public record UpdateModelDto(
        string Title,
        Guid BrandId,
        Guid ToolTypeId,
        Guid? ToolSubtypeId = null);
}
