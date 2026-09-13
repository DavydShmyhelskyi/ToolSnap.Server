using Domain.Models.ToolInfo;

namespace Api.DTOs
{
    public record ModelDto(
        Guid Id,
        string Title,
        Guid BrandId,
        Guid ToolTypeId,
        bool IsGeneric)
    {
        public static ModelDto FromDomain(Model model) =>
            new(
                model.Id.Value,
                model.Title,
                model.BrandId.Value,
                model.ToolTypeId.Value,
                model.IsGeneric);
    }

    public record CreateModelDto(
        string Title,
        Guid BrandId,
        Guid ToolTypeId);

    public record UpdateModelDto(
        string Title,
        Guid BrandId,
        Guid ToolTypeId);
}
