using Domain.Models.Locations;

namespace Api.DTOs
{
    public record LocationTypeDto(Guid Id, string Title, bool IsSystem)
    {
        public static LocationTypeDto FromDomain(LocationType locationType) =>
            new(
                locationType.Id.Value,
                locationType.Title,
                locationType.CompanyId == null);
    }

    public record CreateLocationTypeDto(string Title);

    public record UpdateLocationTypeDto(string Title);
}