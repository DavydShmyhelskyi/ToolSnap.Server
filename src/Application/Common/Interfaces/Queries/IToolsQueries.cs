using Domain.Models.ToolAssignments;
using Domain.Models.ToolInfo;
using Domain.Models.Tools;
using Domain.Models.Users;
using LanguageExt;

namespace Application.Common.Interfaces.Queries
{
    public interface IToolsQueries
    {
        Task<IReadOnlyList<Tool>> GetAllAsync(CancellationToken cancellationToken);
        Task<IReadOnlyList<Tool>> GetPageAsync(int skip, int take, CancellationToken cancellationToken);
        Task<int> CountAsync(CancellationToken cancellationToken);
        Task<IReadOnlyList<Tool>> GetByIdsAsync(IReadOnlyCollection<ToolId> ids, CancellationToken cancellationToken);
        Task<IReadOnlyList<BrandId>> GetUsedBrandIdsAsync(CancellationToken cancellationToken);
        /// <summary>Інструменти компанії, чиї клички передаються в розпізнавання.</summary>
        Task<IReadOnlyList<Tool>> GetWithGeminiNicknameAsync(int take, CancellationToken cancellationToken);
        Task<Option<Tool>> GetByIdAsync(ToolId toolPhotoId, CancellationToken cancellationToken);

        /// <summary>Інструмент компанії за серійним номером (без урахування регістру).</summary>
        Task<Option<Tool>> GetBySerialAsync(string serialNumber, CancellationToken cancellationToken);
        Task<IReadOnlyList<Tool>> GetAllByStatusIdAsync(ToolStatusId toolStatusId, CancellationToken cancellationToken);
        Task<Option<Tool>> GetByTypeAsync(ToolTypeId toolTypeId, CancellationToken cancellationToken);
        Task<Option<Tool>> GetByBrandAsync(BrandId brandId, CancellationToken cancellationToken);
        Task<IReadOnlyList<Tool>> GetAllByTypeAndModelAsync(ToolTypeId toolTypeId, BrandId? brandId, ModelId? modelId, CancellationToken cancellationToken);
        Task<IReadOnlyList<Tool>> GetNotReturnedToolsByUserAsync(UserId userId, CancellationToken cancellationToken);
        Task<IReadOnlyList<Tool>> GetAllAvailableByTypeAndModelAsync(ToolTypeId toolTypeId, BrandId? brandId, ModelId? modelId, CancellationToken cancellationToken);
        Task<IReadOnlyList<Tool>> GetNotReturnedToolsByUserAndTypeAndModelAsync(UserId userId, ToolTypeId toolTypeId, BrandId? brandId, ModelId? modelId, CancellationToken cancellationToken);
        Task<IReadOnlyList<Tool>> GetAnyToolsByTypeAndBrandAsync(ToolTypeId? toolTypeId, BrandId? brandId, CancellationToken cancellationToken);
    }
}
