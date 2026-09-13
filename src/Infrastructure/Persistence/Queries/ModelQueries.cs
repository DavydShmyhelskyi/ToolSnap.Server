using Application.Common.Interfaces.Queries;
using Domain.Models.ToolInfo;
using LanguageExt;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence.Queries
{
    public class ModelQueries(ApplicationDbContext context) : IModelQueries
    {
        public async Task<IReadOnlyList<Model>> GetAllAsync(CancellationToken cancellationToken)
        {
            return await context.Models.ToListAsync(cancellationToken);
        }

        public async Task<IReadOnlyList<Model>> GetAllByBrandAsync(BrandId brandId, CancellationToken cancellationToken)
        {
            return await context.Models
                .Where(m => m.BrandId == brandId)
                .ToListAsync(cancellationToken);
        }

        public async Task<IReadOnlyList<Model>> GetAllByToolTypeAsync(ToolTypeId toolTypeId, CancellationToken cancellationToken)
        {
            return await context.Models
                .Where(m => m.ToolTypeId == toolTypeId)
                .ToListAsync(cancellationToken);
        }

        public async Task<Option<Model>> GetByIdAsync(ModelId modelId, CancellationToken cancellationToken)
        {
            var model = await context.Models.FirstOrDefaultAsync(m => m.Id == modelId, cancellationToken);
            return model != null ? Option<Model>.Some(model) : Option<Model>.None;
        }

        public async Task<Option<Model>> GetByTitleAsync(string title, CancellationToken cancellationToken)
        {
            var model = await context.Models.FirstOrDefaultAsync(m => m.Title == title, cancellationToken);
            return model != null ? Option<Model>.Some(model) : Option<Model>.None;
        }

        public async Task<Option<Model>> GetByBrandTypeTitleAsync(
            BrandId brandId,
            ToolTypeId toolTypeId,
            string title,
            CancellationToken cancellationToken)
        {
            var model = await context.Models.FirstOrDefaultAsync(
                m => m.BrandId == brandId && m.ToolTypeId == toolTypeId && m.Title == title,
                cancellationToken);

            return model != null ? Option<Model>.Some(model) : Option<Model>.None;
        }

        public async Task<Option<Model>> GetGenericAsync(
            BrandId brandId,
            ToolTypeId toolTypeId,
            CancellationToken cancellationToken)
        {
            var model = await context.Models.FirstOrDefaultAsync(
                m => m.BrandId == brandId && m.ToolTypeId == toolTypeId && m.IsGeneric,
                cancellationToken);

            return model != null ? Option<Model>.Some(model) : Option<Model>.None;
        }
    }
}
