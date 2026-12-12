using Domain.Models.ToolTransfers;

namespace Application.Common.Interfaces.Repositories
{
    public interface IToolTransferRepository
    {
        /// <summary>Скасовує запит на передачу, що чекає відповіді: видачу вже закрито.</summary>
        Task CancelForAssignmentAsync(
            Domain.Models.ToolAssignments.ToolAssignmentId assignmentId, CancellationToken cancellationToken);

        Task<ToolTransfer> AddAsync(ToolTransfer entity, CancellationToken cancellationToken);
        Task<ToolTransfer> UpdateAsync(ToolTransfer entity, CancellationToken cancellationToken);
        Task<ToolTransfer> DeleteAsync(ToolTransfer entity, CancellationToken cancellationToken);
    }
}
