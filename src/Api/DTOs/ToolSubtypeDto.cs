using Domain.Models.ToolInfo;

namespace Api.DTOs
{
    public record ToolSubtypeDto(
        Guid Id,
        string Title)
    {
        public static ToolSubtypeDto FromDomain(ToolSubtype subtype) =>
            new(subtype.Id.Value, subtype.Title);
    }
}
