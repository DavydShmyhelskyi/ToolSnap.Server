using Domain.Models.Tools;

namespace Api.DTOs
{
    /// <summary>
    /// Де зараз інструмент: на локації (повернутий) або на руках у працівника.
    /// Інструмента, який ще ніхто не брав, у списку немає.
    /// </summary>
    public record ToolPlacementDto(Guid ToolId, Guid? LocationId, Guid? UserId)
    {
        public static ToolPlacementDto FromDomain(Domain.Models.ToolAssignments.ToolAssignment last)
            => last.ReturnedAt is null
                ? new(last.ToolId.Value, null, last.UserId.Value)
                : new(last.ToolId.Value, last.ReturnedLocationId?.Value, null);
    }

    public record ToolDto(
        Guid Id,
        Guid? ToolTypeId,
        Guid? ToolSubtypeId,
        Guid? BrandId,
        Guid ModelId,
        string? SerialNumber,
        Guid ToolStatusId,
        decimal Price,
        DateTimeOffset CreatedAt,
        string? Nickname = null,
        string? NicknameNote = null,
        bool NicknameInGemini = false)
    {
        public static ToolDto FromDomain(Tool tool) =>
            new(
                tool.Id.Value,
                // Тип, підтип і бренд читаються через модель (Include(t => t.Model)).
                tool.Model?.ToolTypeId.Value,
                tool.Model?.ToolSubtypeId?.Value,
                tool.Model?.BrandId.Value,
                tool.ModelId.Value,
                tool.SerialNumber,
                tool.ToolStatusId.Value,
                tool.Price,
                tool.CreatedAt,
                tool.Nickname,
                tool.NicknameNote,
                tool.NicknameInGemini);
    }

    public record CreateToolDto(
        Guid ToolTypeId,
        Guid? BrandId,
        Guid? ModelId,
        Guid ToolStatusId,
        string? SerialNumber,
        decimal Price = 0);

    public record UpdateToolDto(
        Guid? ToolTypeId,
        Guid? BrandId,
        Guid? ModelId,
        string? SerialNumber,
        decimal? Price = null,
        Guid? ToolStatusId = null);

    public record ToolNicknameDto(string? Nickname, string? Note, bool InGemini);

    public record ChangeToolStatusDto(
        Guid ToolStatusId);

    public class CreateToolWithAssignmentDto
    {
        public Guid UserId { get; set; }
        public Guid ActionTypeId { get; set; }
        public Guid PhotoTypeId { get; set; }
        public Guid LocationId { get; set; }

        public Guid ToolTypeId { get; set; }
        public Guid ToolStatusId { get; set; }
        public Guid? BrandId { get; set; }
        public Guid? ModelId { get; set; }
        public string? SerialNumber { get; set; }
        public decimal Price { get; set; } = 0;

        public IFormFile File { get; set; } = default!;
    }
}
