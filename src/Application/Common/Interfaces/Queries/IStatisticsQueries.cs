namespace Application.Common.Interfaces.Queries
{
    /// <summary>Період статистики: від (включно) до (не включно), у UTC.</summary>
    public record StatsPeriod(DateTime From, DateTime To);

    /// <summary>Видачі та повернення за один день періоду.</summary>
    public record StatsDay(DateOnly Day, int Takes, int Returns);

    /// <summary>
    /// Інструменти за станом; кожен рахується один раз, разом — усі. Позначка адміністратора
    /// важливіша за видачу: втрачений лишається втраченим, навіть якщо видачу не закрито.
    /// </summary>
    public record ToolStates(int Free, int OnHands, int Rented, int Service, int Lost, int WrittenOff);

    /// <summary>Показники однієї компанії.</summary>
    public record CompanyStats(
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
        IReadOnlyList<StatsDay> PerDay,
        ToolStates States);

    /// <summary>Показники одного об'єкта (місця видачі/повернення).</summary>
    public record LocationStats(
        Guid LocationId,
        string Name,
        int Takes,
        int Returns,
        int OnHands,
        int Overdue,
        int DamagedReturns,
        double? AverageHoldHours);

    /// <summary>Показники одного працівника.</summary>
    public record WorkerStats(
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
        DateTime? LastActionAt);

    /// <summary>Картка працівника: його показники й динаміка по днях.</summary>
    public record WorkerCard(WorkerStats Worker, IReadOnlyList<StatsDay> PerDay);

    /// <summary>Подія стрічки «Огляду». Kind: take, return або damage.</summary>
    public record StatsEvent(
        Guid AssignmentId, string Kind, DateTime At, Guid ToolId, string Brand, string Model,
        string ToolType, string Worker, string Location);

    /// <summary>
    /// Усі числа рахуються в базі агрегатними запитами; браузер отримує готові
    /// підсумки, а не списки для підрахунку.
    /// </summary>
    public interface IStatisticsQueries
    {
        Task<CompanyStats> GetCompanyAsync(StatsPeriod period, CancellationToken cancellationToken);

        Task<IReadOnlyList<LocationStats>> GetLocationsAsync(StatsPeriod period, CancellationToken cancellationToken);

        Task<IReadOnlyList<WorkerStats>> GetWorkersAsync(StatsPeriod period, CancellationToken cancellationToken);

        Task<WorkerCard?> GetWorkerAsync(Guid userId, StatsPeriod period, CancellationToken cancellationToken);

        /// <summary>Останні видачі й повернення, найновіші перші.</summary>
        Task<IReadOnlyList<StatsEvent>> GetEventsAsync(int take, CancellationToken cancellationToken);
    }
}
