using Domain.Models.ToolInfo;

namespace Api.DTOs
{
    public record ModelDto(
        Guid Id,
        string Title,
        Guid? BrandId)
    {
        public static ModelDto FromDomain(Model model) =>
            new(
                model.Id.Value,
                model.Title,
                model.BrandId?.Value);
    }

    public record CreateModelDto(
        string Title,
        Guid? BrandId = null);

    public record UpdateModelDto(
        string Title,
        Guid? BrandId = null);
}
