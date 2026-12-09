using Domain.Models.ToolAssignments;
using Domain.Models.ToolLiabilities;
using Domain.Models.Tools;
using Domain.Models.Users;
using LanguageExt;

namespace Application.Common.Interfaces.Queries
{
    public interface IToolLiabilityQueries
    {
        Task<IReadOnlyList<ToolLiability>> GetAllAsync(CancellationToken cancellationToken);
        Task<Option<ToolLiability>> GetByIdAsync(ToolLiabilityId id, CancellationToken cancellationToken);
        Task<Option<ToolLiability>> GetOpenByToolAssignmentIdAsync(ToolAssignmentId assignmentId, CancellationToken cancellationToken);
        Task<IReadOnlyList<ToolLiability>> GetAllByToolAsync(ToolId toolId, CancellationToken cancellationToken);
        Task<IReadOnlyList<ToolLiability>> GetAllByWorkerAsync(UserId userId, CancellationToken cancellationToken);
        Task<IReadOnlyList<ToolLiability>> GetOpenByWorkerAsync(UserId userId, CancellationToken cancellationToken);

        // Записи, які бачить сам працівник: підтверджені борги та рішення по них.
        Task<IReadOnlyList<ToolLiability>> GetConfirmedByWorkerAsync(UserId userId, CancellationToken cancellationToken);

        /// <summary>Непогашені борги (Damaged/Lost) по всій компанії.</summary>
        Task<IReadOnlyList<ToolLiability>> GetOpenDebtsAsync(CancellationToken cancellationToken);

        /// <summary>Квитанція чекає розгляду або пошкодження чекає підтвердження.</summary>
        Task<IReadOnlyList<ToolLiability>> GetNeedingAttentionAsync(CancellationToken cancellationToken);

        /// <summary>Непогашені борги конкретного працівника.</summary>
        Task<IReadOnlyList<ToolLiability>> GetOpenDebtsByWorkerAsync(UserId userId, CancellationToken cancellationToken);

        Task<(decimal TotalValue, int ToolCount)> GetInventoryStatsAsync(CancellationToken cancellationToken);
        Task<(decimal TotalValue, int ToolCount)> GetWorkerOnHandsStatsAsync(UserId userId, CancellationToken cancellationToken);

        /// <summary>Сума й кількість непогашених боргів працівника.</summary>
        Task<(decimal TotalDebt, int Count)> GetWorkerDebtStatsAsync(UserId userId, CancellationToken cancellationToken);
    }
}
