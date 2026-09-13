namespace Domain.Models.ToolInfo
{
    public class Brand
    {
        public BrandId Id { get; set; }
        // Глобальний довідник: бренди спільні для всіх компаній, тому company_id тут немає.
        public string Title { get; set; }

        // navigation properties
        // Інструменти/детекції звʼязані з брендом лише через Model (3НФ).
        public IEnumerable<Model> Models { get; private set; } = new List<Model>();

        public Brand(BrandId id, string title)
        {
            Id = id;
            Title = title;
        }
        public static Brand New(string title)
    => new(BrandId.New(), title.Trim().ToLower());

        public void Update(string title)
            => Title = title.Trim().ToLower();
    }
}
