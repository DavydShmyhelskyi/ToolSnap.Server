using Application.Common.Interfaces.Queries;
using Domain.Models.ToolInfo;
using Domain.Models.Tools;
using Domain.Models.Users;
using LanguageExt;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence.Queries
{
    public class ToolsQueries(ApplicationDbContext context) : IToolsQueries
    {
        // Тип і бренд інструмента живуть на моделі, тому Model підвантажується
        // завжди: без неї ToolDto не може віддати ToolTypeId/BrandId.
        private IQueryable<Tool> Tools => context.Tools.Include(t => t.Model);

        public async Task<IReadOnlyList<Tool>> GetAllAsync(CancellationToken cancellationToken)
        {
            return await Tools.ToListAsync(cancellationToken);
        }

        public async Task<IReadOnlyList<Tool>> GetPageAsync(int skip, int take, CancellationToken cancellationToken)
        {
            return await Tools
                .OrderBy(t => t.CreatedAt)
                .ThenBy(t => t.Id)
                .Skip(skip)
                .Take(take)
                .ToListAsync(cancellationToken);
        }

        public async Task<int> CountAsync(CancellationToken cancellationToken)
        {
            return await context.Tools.CountAsync(cancellationToken);
        }

        public async Task<IReadOnlyList<Tool>> GetByIdsAsync(IReadOnlyCollection<ToolId> ids, CancellationToken cancellationToken)
        {
            return await Tools
                .Where(t => ids.Contains(t.Id))
                .ToListAsync(cancellationToken);
        }

        // Distinct brands actually present in inventory - used to prune the
        // Gemini detection prompt to models of stocked brands only.
        public async Task<IReadOnlyList<Tool>> GetWithGeminiNicknameAsync(int take,
            CancellationToken cancellationToken) =>
            await context.Tools.AsNoTracking().Include(t => t.Model)
                .Where(t => t.NicknameInGemini && t.Nickname != null)
                .OrderBy(t => t.Nickname)
                .Take(take)
                .ToListAsync(cancellationToken);

        public async Task<IReadOnlyList<BrandId>> GetUsedBrandIdsAsync(CancellationToken cancellationToken)
        {
            return await context.Tools
                .Select(t => t.Model!.BrandId)
                .Distinct()
                .ToListAsync(cancellationToken);
        }

        public async Task<Option<Tool>> GetByIdAsync(ToolId toolPhotoId, CancellationToken cancellationToken)
        {
            var tool = await Tools.FirstOrDefaultAsync(t => t.Id == toolPhotoId, cancellationToken);
            return tool != null ? Option<Tool>.Some(tool) : Option<Tool>.None;
        }

        public async Task<IReadOnlyList<Tool>> GetAllByStatusIdAsync(ToolStatusId toolStatusId, CancellationToken cancellationToken)
        {
            return await Tools.Where(t => t.ToolStatusId == toolStatusId).ToListAsync(cancellationToken);
        }

        public async Task<Option<Tool>> GetBySerialAsync(string serialNumber, CancellationToken cancellationToken)
        {
            var serial = serialNumber.Trim().ToLower();
            var tool = await Tools.FirstOrDefaultAsync(
                t => t.SerialNumber != null && t.SerialNumber.ToLower() == serial, cancellationToken);
            return tool != null ? Option<Tool>.Some(tool) : Option<Tool>.None;
        }

        public async Task<Option<Tool>> GetByTypeAsync(ToolTypeId toolTypeId, CancellationToken cancellationToken)
        {
            var tool = await Tools.FirstOrDefaultAsync(t => t.Model!.ToolTypeId == toolTypeId, cancellationToken);
            return tool != null ? Option<Tool>.Some(tool) : Option<Tool>.None;
        }

        public async Task<Option<Tool>> GetByBrandAsync(BrandId brandId, CancellationToken cancellationToken)
        {
            var tool = await Tools.FirstOrDefaultAsync(t => t.Model!.BrandId == brandId, cancellationToken);
            return tool != null ? Option<Tool>.Some(tool) : Option<Tool>.None;
        }

        public async Task<IReadOnlyList<Tool>> GetAllByTypeAndModelAsync(ToolTypeId toolTypeId, BrandId? brandId, ModelId? modelId, CancellationToken cancellationToken)
        {
            var query = Tools.Where(t => t.Model!.ToolTypeId == toolTypeId);

            if (brandId is not null)
            {
                query = query.Where(t => t.Model!.BrandId == brandId);
            }

            if (modelId is not null)
            {
                query = query.Where(t => t.ModelId == modelId);
            }

            return await query.ToListAsync(cancellationToken);
        }

        public async Task<IReadOnlyList<Tool>> GetNotReturnedToolsByUserAsync(
            UserId userId,
            CancellationToken cancellationToken)
        {
            return await context.ToolAssignments
                .Where(ta =>
                    ta.UserId == userId &&
                    ta.ReturnedAt == null &&
                    ta.ReturnedLocationId == null &&
                    ta.ReturnedDetectedToolId == null)
                .Include(ta => ta.Tool)
                    .ThenInclude(t => t!.Model)
                .Select(ta => ta.Tool!)
                .Distinct()
                .ToListAsync(cancellationToken);
        }

        public async Task<IReadOnlyList<Tool>> GetAllAvailableByTypeAndModelAsync(
           ToolTypeId toolTypeId,
           BrandId? brandId,
           ModelId? modelId,
           CancellationToken cancellationToken)
        {
            var query = Tools.Where(t => t.Model!.ToolTypeId == toolTypeId);

            if (brandId is not null)
            {
                query = query.Where(t => t.Model!.BrandId == brandId);
            }

            if (modelId is not null)
            {
                query = query.Where(t => t.ModelId == modelId);
            }

            // ❗ ВАЖЛИВО: виключаємо інструменти, які мають активне призначення
            query = query.Where(t =>
                !context.ToolAssignments.Any(ta =>
                    ta.ToolId == t.Id &&
                    ta.ReturnedAt == null &&
                    ta.ReturnedLocationId == null &&
                    ta.ReturnedDetectedToolId == null));

            // Інструмент в оренді в клієнта працівнику не видається.
            query = query.Where(t => !context.RentalItems.Any(i => i.ToolId == t.Id && i.ReturnedAt == null));

            return await query.ToListAsync(cancellationToken);
        }

        public async Task<IReadOnlyList<Tool>> GetNotReturnedToolsByUserAndTypeAndModelAsync(
            UserId userId,
            ToolTypeId toolTypeId,
            BrandId? brandId,
            ModelId? modelId,
            CancellationToken cancellationToken)
        {
            var query = context.ToolAssignments
                .Include(ta => ta.Tool)
                    .ThenInclude(t => t!.Model)
                .Where(ta =>
                    ta.UserId == userId &&
                    ta.ReturnedAt == null &&
                    ta.ReturnedLocationId == null &&
                    ta.ReturnedDetectedToolId == null &&
                    ta.Tool != null &&
                    ta.Tool.Model!.ToolTypeId == toolTypeId);

            if (brandId is not null)
            {
                query = query.Where(ta => ta.Tool!.Model!.BrandId == brandId);
            }

            if (modelId is not null)
            {
                query = query.Where(ta => ta.Tool!.ModelId == modelId);
            }

            return await query
                .Select(ta => ta.Tool!)
                .Distinct()
                .ToListAsync(cancellationToken);
        }

        public async Task<IReadOnlyList<Tool>> GetAnyToolsByTypeAndBrandAsync(
            ToolTypeId? toolTypeId,
            BrandId? brandId,
            CancellationToken cancellationToken)
        {
            var query = Tools;

            if (toolTypeId is not null)
                query = query.Where(t => t.Model!.ToolTypeId == toolTypeId);

            if (brandId is not null)
                query = query.Where(t => t.Model!.BrandId == brandId);

            return await query.ToListAsync(cancellationToken);
        }
    }
}
