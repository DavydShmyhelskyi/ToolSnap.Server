using Domain.Models.ToolInfo;
using LanguageExt;

namespace Application.Common.Interfaces.Queries
{
    public interface IModelQueries
    {
        Task<IReadOnlyList<Model>> GetAllAsync(CancellationToken cancellationToken);
        Task<IReadOnlyList<Model>> GetAllByBrandAsync(BrandId brandId, CancellationToken cancellationToken);
        Task<IReadOnlyList<Model>> GetAllByToolTypeAsync(ToolTypeId toolTypeId, CancellationToken cancellationToken);
        Task<Option<Model>> GetByIdAsync(ModelId modelId, CancellationToken cancellationToken);
        Task<Option<Model>> GetByTitleAsync(string title, CancellationToken cancellationToken);

        /// <summary>Модель за повним бізнес-ключем (бренд, тип, назва).</summary>
        Task<Option<Model>> GetByBrandTypeTitleAsync(
            BrandId brandId,
            ToolTypeId toolTypeId,
            string title,
            CancellationToken cancellationToken);

        /// <summary>Узагальнена (IsGeneric) модель для пари (бренд, тип).</summary>
        Task<Option<Model>> GetGenericAsync(
            BrandId brandId,
            ToolTypeId toolTypeId,
            CancellationToken cancellationToken);
    }
}
