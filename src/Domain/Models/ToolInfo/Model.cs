using Domain.Models.DetectedTools;
using Domain.Models.Tools;

namespace Domain.Models.ToolInfo
{
    public class Model : ICompanyDictionaryEntry
    {
        /// <summary><c>null</c> — системний запис, спільний для всіх компаній.</summary>
        public Guid? CompanyId { get; set; }

        public ModelId Id { get; set; }
        public string Title { get; private set; }

        // Бренд і тип обов'язкові: модель — єдина точка, через яку інструмент і
        // детекція дізнаються свій тип та бренд (tools/detected_tools власних
        // brand_id/tool_type_id не мають — це були транзитивні залежності).
        public BrandId BrandId { get; private set; }
        public ToolTypeId ToolTypeId { get; private set; }

        // Підтип (електричний / бензиновий / ручний) — властивість саме
        // моделі: одна й та сама пила буває і електричною, і бензиновою.
        // Необов'язковий: старі записи можуть його не мати.
        public ToolSubtypeId? ToolSubtypeId { get; private set; }

        // Узагальнена модель типу ("<тип> (generic)") — заглушка для інструментів
        // і детекцій, де конкретну модель не розпізнано; створюється на вимогу.
        public bool IsGeneric { get; private set; }

        // navigation properties
        public Brand? Brand { get; private set; }
        public ToolType? ToolType { get; private set; }
        public ToolSubtype? ToolSubtype { get; private set; }
        public IEnumerable<Tool> Tools { get; private set; } = new List<Tool>();
        public IEnumerable<DetectedTool> DetectedTools { get; private set; } = new List<DetectedTool>();

        private Model(
            ModelId id,
            string title,
            BrandId brandId,
            ToolTypeId toolTypeId,
            ToolSubtypeId? toolSubtypeId,
            bool isGeneric)
        {
            Id = id;
            Title = title;
            BrandId = brandId;
            ToolTypeId = toolTypeId;
            ToolSubtypeId = toolSubtypeId;
            IsGeneric = isGeneric;
        }

        public static Model New(
            string title,
            BrandId brandId,
            ToolTypeId toolTypeId,
            bool isGeneric = false,
            ToolSubtypeId? toolSubtypeId = null)
            => new(ModelId.New(), title.Trim().ToLower(), brandId, toolTypeId, toolSubtypeId, isGeneric);

        public void Update(
            string title,
            BrandId brandId,
            ToolTypeId toolTypeId,
            ToolSubtypeId? toolSubtypeId = null)
        {
            Title = title.Trim().ToLower();
            BrandId = brandId;
            ToolTypeId = toolTypeId;
            ToolSubtypeId = toolSubtypeId;
        }
    }
}
