namespace Domain.Models.ToolInfo
{
    public class ToolType
    {
        public ToolTypeId Id { get; set; }
        // Глобальний довідник: типи спільні для всіх компаній, тому company_id тут немає.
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
