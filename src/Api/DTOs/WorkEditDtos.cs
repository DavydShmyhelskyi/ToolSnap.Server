namespace Api.DTOs;

public record EditPolicyDto(int MaxDays, int CloseWorkingDay, int CloseHour);

public record OwnBreakDto(DateTime StartedAt, DateTime EndedAt);

public record SaveOwnShiftDto(
    Guid? LocationId, DateTime StartedAt, DateTime EndedAt, IReadOnlyList<OwnBreakDto>? Breaks, string Reason);

public record EditWorkReportDto(string Note);

public record WorkReportEditDto(
    DateTime EditedAt, string? EditorName, string? OldNote, string? NewNote, int PhotosAdded, int PhotosRemoved);
