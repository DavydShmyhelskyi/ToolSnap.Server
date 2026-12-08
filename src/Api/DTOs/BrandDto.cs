using Domain.Models.ToolInfo;

namespace Api.DTOs
{
    public record BrandDto(
        Guid Id,
        string Title,
        bool IsSystem)
    {
        public static BrandDto FromDomain(Brand brand) =>
            new(
                brand.Id.Value,
                brand.Title,
                brand.CompanyId == null);
    }

    public record CreateBrandDto(
        string Title);

    public record UpdateBrandDto(
        string Title);
}
