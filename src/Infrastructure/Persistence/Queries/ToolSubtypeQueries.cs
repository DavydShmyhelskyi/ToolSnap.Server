using Application.Common.Interfaces.Queries;
using Domain.Models.ToolInfo;
using LanguageExt;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence.Queries
{
    public class ToolSubtypeQueries(ApplicationDbContext context) : IToolSubtypeQueries
    {
        public async Task<IReadOnlyList<ToolSubtype>> GetAllAsync(CancellationToken cancellationToken)
            => await context.ToolSubtypes.ToListAsync(cancellationToken);

        public async Task<Option<ToolSubtype>> GetByIdAsync(ToolSubtypeId id, CancellationToken cancellationToken)
        {
            var entity = await context.ToolSubtypes.FirstOrDefaultAsync(t => t.Id == id, cancellationToken);
            return entity != null ? Option<ToolSubtype>.Some(entity) : Option<ToolSubtype>.None;
        }

        public async Task<Option<ToolSubtype>> GetByTitleAsync(string title, CancellationToken cancellationToken)
        {
            var entity = await context.ToolSubtypes.FirstOrDefaultAsync(t => t.Title == title, cancellationToken);
            return entity != null ? Option<ToolSubtype>.Some(entity) : Option<ToolSubtype>.None;
        }
    }
}
