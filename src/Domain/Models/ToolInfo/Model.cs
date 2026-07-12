using Domain.Models.DetectedTools;
using Domain.Models.Tools;

namespace Domain.Models.ToolInfo
{
    public class Model : ITenantOwned
    {
        public ModelId Id { get; set; }
        public Guid CompanyId { get; set; }
        public string Title { get; set; }
        public BrandId? BrandId { get; private set; }

        // navigation properties
        public Brand? Brand { get; private set; }
        public IEnumerable<Tool> Tools { get; private set; } = new List<Tool>();
        public IEnumerable<DetectedTool> DetectedTools { get; private set; } = new List<DetectedTool>();

        public Model(ModelId id, string title)
        {
            Id = id;
            Title = title;
        }
        public static Model New(string title, BrandId? brandId = null)
    => new(ModelId.New(), title.Trim().ToLower()) { BrandId = brandId };

        public void Update(string title, BrandId? brandId = null)
        {
            Title = title.Trim().ToLower();
            BrandId = brandId;
        }
    }
}
