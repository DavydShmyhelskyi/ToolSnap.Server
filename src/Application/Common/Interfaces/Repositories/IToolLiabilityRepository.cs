using Domain.Models.ToolLiabilities;

namespace Application.Common.Interfaces.Repositories
{
    public interface IToolLiabilityRepository
    {
        Task<ToolLiability> AddAsync(ToolLiability entity, CancellationToken cancellationToken);
        Task<IReadOnlyList<ToolLiability>> AddRangeAsync(IEnumerable<ToolLiability> entities, CancellationToken cancellationToken);
        Task<ToolLiability> UpdateAsync(ToolLiability entity, CancellationToken cancellationToken);
        Task<ToolLiability> DeleteAsync(ToolLiability entity, CancellationToken cancellationToken);
        Task<ToolLiabilityClaim> AddClaimAsync(ToolLiabilityClaim claim, CancellationToken cancellationToken);
        Task DeleteClaimsAsync(IReadOnlyCollection<ToolLiabilityClaim> claims, CancellationToken cancellationToken);
        Task<IReadOnlyList<ToolLiability>> UpdateRangeAsync(IEnumerable<ToolLiability> entities, CancellationToken cancellationToken);
    }
}
