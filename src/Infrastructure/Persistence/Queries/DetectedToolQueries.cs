using Application.Common.Interfaces.Queries;
using Domain.Models.DetectedTools;
using Domain.Models.PhotoSessions;
using LanguageExt;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence.Queries
{
    public class DetectedToolQueries(ApplicationDbContext context) : IDetectedToolQueries
    {
        // Тип і бренд розпізнаного читаються через модель, тому вона потрібна
        // кожному читанню (DetectedToolDto бере з неї ToolTypeId/BrandId).
        private IQueryable<DetectedTool> DetectedTools => context.DetectedTools.Include(dt => dt.Model);

        public async Task<IReadOnlyList<DetectedTool>> GetAllAsync(CancellationToken cancellationToken)
        {
            return await DetectedTools.AsNoTrackingWithIdentityResolution()
                .ToListAsync(cancellationToken);
        }

        public async Task<IReadOnlyList<DetectedTool>> GetPageAsync(int skip, int take, CancellationToken cancellationToken)
        {
            return await DetectedTools.AsNoTracking()
                .OrderBy(dt => dt.Id)
                .Skip(skip)
                .Take(take)
                .ToListAsync(cancellationToken);
        }

        public async Task<int> CountAsync(CancellationToken cancellationToken)
        {
            return await context.DetectedTools.CountAsync(cancellationToken);
        }

        public async Task<Option<DetectedTool>> GetByIdAsync(DetectedToolId detectedToolId, CancellationToken cancellationToken)
        {
            var detectedTool = await DetectedTools
                .FirstOrDefaultAsync(dt => dt.Id == detectedToolId, cancellationToken);
            return detectedTool != null ? Option<DetectedTool>.Some(detectedTool) : Option<DetectedTool>.None;
        }

        public async Task<IReadOnlyList<DetectedTool>> GetByPhotoSessionIdAsync(PhotoSessionId photoSessionId, CancellationToken cancellationToken)
        {
            return await DetectedTools
                .Where(dt => dt.PhotoSessionId == photoSessionId).ToListAsync(cancellationToken);
        }
    }
}