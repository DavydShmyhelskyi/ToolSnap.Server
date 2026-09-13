using Domain.Models.ToolInfo;
using LanguageExt;

namespace Application.Common.Interfaces.Services
{
    /// <summary>
    /// Єдина точка, де (тип, бренд, модель) перетворюються на ModelId.
    /// Після нормалізації tools/detected_tools не мають власних tool_type_id і
    /// brand_id — тип та бренд живуть тільки на моделі, тому будь-який виклик,
    /// що приймає тип/бренд від клієнта або від Gemini, проходить сюди.
    /// </summary>
    public interface IModelResolver
    {
        /// <summary>
        /// Повертає модель для інструмента. Якщо modelId задано — перевіряє, що
        /// вона існує й узгоджена з типом/брендом; якщо ні — знаходить або
        /// створює узагальнену (IsGeneric) модель для (тип, бренд).
        /// </summary>
        Task<Either<ModelResolutionError, Model>> ResolveAsync(
            ToolTypeId toolTypeId,
            BrandId? brandId,
            ModelId? modelId,
            CancellationToken cancellationToken);

        /// <summary>
        /// Бренд-заглушка "generic" — власник узагальнених моделей для випадків,
        /// коли бренд не розпізнано. Створюється на вимогу.
        /// </summary>
        Task<Brand> GetOrCreateGenericBrandAsync(CancellationToken cancellationToken);
    }

    public enum ModelResolutionErrorKind
    {
        ToolTypeNotFound,
        BrandNotFound,
        ModelNotFound,
        ModelTypeMismatch,
        ModelBrandMismatch
    }

    public record ModelResolutionError(ModelResolutionErrorKind Kind, Guid Id);
}
