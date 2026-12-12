using Application.Common.Interfaces.Services;
using Domain.Models.Evidence;

namespace Api.DTOs;

public record AttentionFlagDto(
    Guid Id, string SubjectType, Guid SubjectId, string Action, string Code, string Severity, string? Details,
    DateTime CreatedAt, DateTime? ReviewedAt, Guid? ReviewedByUserId, string? ReviewedByName, string? ReviewComment)
{
    public static AttentionFlagDto FromDomain(AttentionItem item)
    {
        var f = item.Flag;
        return new(f.Id, f.SubjectType, f.SubjectId, f.Action, f.Code, f.Severity, f.Details,
            f.CreatedAt, f.ReviewedAt, f.ReviewedByUserId, item.ReviewerName, f.ReviewComment);
    }
}

public record ActionEvidenceDto(
    Guid Id, string Action, Guid UserId, Guid? PhotoSessionId, DateTime? ClientAt, DateTime ReceivedAt,
    double? Latitude, double? Longitude, double? DistanceMeters, decimal? UsageValue)
{
    public static ActionEvidenceDto FromDomain(ActionEvidence e) => new(
        e.Id, e.Action, e.UserId, e.PhotoSessionId, e.ClientAt, e.ReceivedAt,
        e.Latitude, e.Longitude, e.DistanceMeters, e.UsageValue);
}

public record ReviewAttentionFlagDto(string? Comment);
