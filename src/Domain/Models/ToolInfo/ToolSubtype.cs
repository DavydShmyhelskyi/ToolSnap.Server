namespace Domain.Models.ToolInfo
{
    /// <summary>
    /// Підтип інструмента — джерело живлення чи спосіб приводу: електричний,
    /// бензиновий, ручний. Тип (ToolType) відповідає на питання «що це» —
    /// дриль, молоток, болгарка; підтип — «чим працює».
    ///
    /// Підтип належить моделі, а не типу: одна й та сама пила буває і
    /// електричною, і бензиновою.
    /// </summary>
    public class ToolSubtype
    {
        public ToolSubtypeId Id { get; set; }
        // Глобальний довідник: спільний для всіх компаній, company_id немає.
        public string Title { get; set; }

        public IEnumerable<Model> Models { get; private set; } = new List<Model>();

        public ToolSubtype(ToolSubtypeId id, string title)
        {
            Id = id;
            Title = title;
        }

        public static ToolSubtype New(string title)
            => new(ToolSubtypeId.New(), title.Trim().ToLower());

        public void Update(string title)
            => Title = title.Trim().ToLower();
    }
}
