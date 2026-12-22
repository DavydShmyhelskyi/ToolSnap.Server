using Application.Common.Interfaces.Queries;
using Domain.Models;
using Domain.Models.ToolPhotos;
using Domain.Models.Tools;
using LanguageExt;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence.Queries
{
    public class ToolPhotosQueries(ApplicationDbContext context) : IToolPhotosQueries
    {
        public async Task<IReadOnlyList<ToolPhoto>> GetAllAsync(CancellationToken cancellationToken)
        {
            return await context.ToolPhotos.Include(x => x.File).ToListAsync(cancellationToken);
        }

        public async Task<Option<ToolPhoto>> GetByIdAsync(ToolPhotoId toolPhotoId, CancellationToken cancellationToken)
        {
            var toolPhoto = await context.ToolPhotos.Include(x => x.File).FirstOrDefaultAsync(tp => tp.Id == toolPhotoId, cancellationToken);
            return toolPhoto != null ? Option<ToolPhoto>.Some(toolPhoto) : Option<ToolPhoto>.None;
        }

        public Task<ToolPhoto?> GetCoverAsync(ToolId toolId, CancellationToken cancellationToken) =>
            context.ToolPhotos.AsNoTracking().Include(p => p.File)
                .Where(p => p.ToolId == toolId && p.File != null)
                .OrderByDescending(p => p.PhotoType!.Title == SystemEntries.PhotoTypes[0])
                .ThenByDescending(p => p.UploadDate)
                .FirstOrDefaultAsync(cancellationToken);

        public async Task<IReadOnlyList<ToolPhoto>> GetAllByToolAsync(ToolId toolId, CancellationToken cancellationToken)
        {
            return await context.ToolPhotos.Include(x => x.File).Where(tp => tp.ToolId == toolId).ToListAsync(cancellationToken);
        }

        public async Task<Option<ToolPhoto>> GetByToolIdAndPhotoTypeIdAsync(ToolId toolId, PhotoTypeId photoTypeId, CancellationToken cancellationToken)
        {
            var entity = await context.ToolPhotos.Include(x => x.File)
                .Where(tp => tp.ToolId == toolId && tp.PhotoTypeId == photoTypeId)
                .OrderByDescending(tp => tp.UploadDate)
                .FirstOrDefaultAsync(cancellationToken);

            return entity is null
                ? Option<ToolPhoto>.None
                : Prelude.Some(entity);
        }
    }
}
