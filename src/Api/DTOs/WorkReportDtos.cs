using Domain.Models.WorkReports;

namespace Api.DTOs
{
    public record WorkReportPhotoDto(Guid Id, int Position);

    public record WorkReportCommentDto(Guid Id, Guid AuthorId, string? AuthorName, string Text, DateTime CreatedAt)
    {
        public static WorkReportCommentDto FromDomain(WorkReportComment comment) => new(
            comment.Id, comment.AuthorId.Value, comment.Author?.FullName, comment.Text, comment.CreatedAt);
    }

    /// <param name="Status"><c>submitted</c>, <c>accepted</c> або <c>needs_info</c>.</param>
    public record WorkReportDto(
        Guid Id,
        Guid UserId,
        string? UserName,
        Guid LocationId,
        string? LocationName,
        Guid? ShiftId,
        DateTime OccurredAt,
        string Note,
        double? Latitude,
        double? Longitude,
        string Status,
        string? ReviewerName,
        DateTime? ReviewedAt,
        IReadOnlyList<WorkReportPhotoDto> Photos,
        IReadOnlyList<Guid> ToolIds,
        IReadOnlyList<WorkReportCommentDto> Comments,
        // Позначка «відредаговано».
        DateTime? EditedAt = null)
    {
        public static WorkReportDto FromDomain(WorkReport report) => new(
            report.Id,
            report.UserId.Value,
            report.User?.FullName,
            report.LocationId.Value,
            report.Location?.Name,
            report.ShiftId,
            report.OccurredAt,
            report.Note,
            report.Latitude,
            report.Longitude,
            report.Status,
            report.Reviewer?.FullName,
            report.ReviewedAt,
            report.Photos.Where(p => p.RemovedAt == null).OrderBy(p => p.Position).Select(p => new WorkReportPhotoDto(p.Id, p.Position)).ToList(),
            report.Tools.Select(t => t.ToolId.Value).ToList(),
            report.Comments.OrderBy(c => c.CreatedAt).Select(WorkReportCommentDto.FromDomain).ToList(),
            report.EditedAt);
    }

    public record ReviewWorkReportDto(string Status, string? Comment);

    public record CommentWorkReportDto(string Text);
}
