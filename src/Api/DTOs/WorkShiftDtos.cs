using Domain.Models.WorkTime;

namespace Api.DTOs
{
    public record WorkBreakDto(Guid Id, DateTime StartedAt, DateTime? EndedAt)
    {
        public static WorkBreakDto FromDomain(WorkBreak item) => new(item.Id, item.StartedAt, item.EndedAt);
    }

    /// <param name="WorkedMinutes">Від початку до кінця (відкрита — до зараз) мінус перерви.</param>
    /// <param name="NeedsReview">Відкрита понад 16 годин: працівник, імовірно, забув її закрити.</param>
    public record WorkShiftDto(
        Guid Id,
        Guid UserId,
        string? UserName,
        Guid LocationId,
        string? LocationName,
        DateTime StartedAt,
        DateTime? EndedAt,
        double? StartLatitude,
        double? StartLongitude,
        double? EndLatitude,
        double? EndLongitude,
        string Source,
        string? Note,
        int WorkedMinutes,
        bool NeedsReview,
        IReadOnlyList<WorkBreakDto> Breaks,
        // «Змінено»; «додано вручну» видно з Source = manual.
        DateTime? EditedAt = null,
        // Телефон прислав зміну вже після строку, коли працівник міг би внести її сам.
        bool ReceivedLate = false)
    {
        public static WorkShiftDto FromDomain(WorkShift shift)
        {
            var now = DateTime.UtcNow;
            return new WorkShiftDto(
                shift.Id,
                shift.UserId.Value,
                shift.User?.FullName,
                shift.LocationId.Value,
                shift.Location?.Name,
                shift.StartedAt,
                shift.EndedAt,
                shift.StartLatitude,
                shift.StartLongitude,
                shift.EndLatitude,
                shift.EndLongitude,
                shift.Source,
                shift.Note,
                (int)shift.Worked(now).TotalMinutes,
                shift.NeedsReview(now),
                shift.Breaks.OrderBy(b => b.StartedAt).Select(WorkBreakDto.FromDomain).ToList(),
                shift.EditedAt);
        }
    }

    public record WorkShiftEditDto(
        Guid Id,
        Guid EditedBy,
        string? EditorName,
        DateTime EditedAt,
        DateTime OldStartedAt,
        DateTime? OldEndedAt,
        DateTime NewStartedAt,
        DateTime? NewEndedAt,
        string Reason,
        int? OldWorkedMinutes = null,
        int? NewWorkedMinutes = null)
    {
        public static WorkShiftEditDto FromDomain(WorkShiftEdit edit) => new(
            edit.Id, edit.EditedBy.Value, edit.Editor?.FullName, edit.EditedAt,
            edit.OldStartedAt, edit.OldEndedAt, edit.NewStartedAt, edit.NewEndedAt, edit.Reason,
            edit.OldWorkedMinutes, edit.NewWorkedMinutes);
    }

    /// <summary>Виправлення часу адміністратором; причина обов'язкова.</summary>
    public record CorrectWorkShiftDto(DateTime StartedAt, DateTime? EndedAt, string Reason);

    /// <summary>Табель: підсумок по працівнику за період.</summary>
    public record WorkTimeWorkerDto(
        Guid UserId,
        string FullName,
        int Shifts,
        int WorkedMinutes,
        int OpenShifts,
        int NeedsReview,
        IReadOnlyList<WorkTimeDayDto> Days);

    public record WorkTimeDayDto(DateOnly Day, int WorkedMinutes);

    public record WorkTimeStatsDto(
        DateTime From,
        DateTime To,
        int WorkedMinutes,
        int Shifts,
        int NeedsReview,
        IReadOnlyList<WorkTimeWorkerDto> Workers);
}
