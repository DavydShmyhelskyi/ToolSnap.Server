using Domain.Models.ToolInfo;
using LanguageExt;

namespace Application.Common.Interfaces.Queries
{
    public interface IToolSubtypeQueries
    {
        Task<IReadOnlyList<ToolSubtype>> GetAllAsync(CancellationToken cancellationToken);
        Task<Option<ToolSubtype>> GetByIdAsync(ToolSubtypeId id, CancellationToken cancellationToken);
        Task<Option<ToolSubtype>> GetByTitleAsync(string title, CancellationToken cancellationToken);
    }
}
