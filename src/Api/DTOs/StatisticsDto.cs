using Application.Common.Interfaces.Queries;

namespace Api.DTOs
{
    public record StatsPeriodDto(DateTime From, DateTime To);

    public record StatsDayDto(DateOnly Day, int Takes, int Returns);

    public record CompanyStatsDto(
        StatsPeriodDto Period,
        int ToolsTotal,
        int OnHands,
        int Overdue,
        int Takes,
        int Returns,
        int DamagedReturns,
        int ActiveWorkers,
        double? AverageHoldHours,
        int DebtCount,
        decimal DebtAmount,
        IReadOnlyList<StatsDayDto> PerDay,
        ToolStates States)
    {
        public static CompanyStatsDto FromDomain(CompanyStats s, StatsPeriod p) => new(
            new StatsPeriodDto(p.From, p.To), s.ToolsTotal, s.OnHands, s.Overdue, s.Takes, s.Returns,
            s.DamagedReturns, s.ActiveWorkers, s.AverageHoldHours, s.DebtCount, s.DebtAmount,
            s.PerDay.Select(d => new StatsDayDto(d.Day, d.Takes, d.Returns)).ToList(), s.States);
    }

    public record LocationStatsDto(
        Guid LocationId,
        string Name,
        int Takes,
        int Returns,
        int OnHands,
        int Overdue,
        int DamagedReturns,
        double? AverageHoldHours)
    {
        public static LocationStatsDto FromDomain(LocationStats s) => new(
            s.LocationId, s.Name, s.Takes, s.Returns, s.OnHands, s.Overdue, s.DamagedReturns, s.AverageHoldHours);
    }

    public record WorkerStatsDto(
        Guid UserId,
        string FullName,
        int Takes,
        int Returns,
        int OnHands,
        int Overdue,
        int DamagedReturns,
        double? AverageHoldHours,
        int DebtCount,
        decimal DebtAmount,
        DateTime? LastActionAt)
    {
        public static WorkerStatsDto FromDomain(WorkerStats s) => new(
            s.UserId, s.FullName, s.Takes, s.Returns, s.OnHands, s.Overdue, s.DamagedReturns,
            s.AverageHoldHours, s.DebtCount, s.DebtAmount, s.LastActionAt);
    }

    public record WorkerCardDto(StatsPeriodDto Period, WorkerStatsDto Worker, IReadOnlyList<StatsDayDto> PerDay);
}
