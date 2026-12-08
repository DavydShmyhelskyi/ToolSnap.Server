namespace Domain.Models.ToolInfo
{
    public class ToolType : ICompanyDictionaryEntry
    {
        /// <summary><c>null</c> — системний запис, спільний для всіх компаній.</summary>
        public Guid? CompanyId { get; set; }

        public ToolTypeId Id { get; set; }
        public string Title { get; set; }

        // navigation properties
        // Інструменти/детекції пов'язані з типом лише через Model (3НФ).
        public IEnumerable<Model> Models { get; private set; } = new List<Model>();

        public ToolType(ToolTypeId id, string title)
        {
            Id = id;
            Title = title;
        }
        public static ToolType New(string title)
    => new(ToolTypeId.New(), title.Trim().ToLower());

        public void Update(string title)
            => Title = title.Trim().ToLower();
    }
}
