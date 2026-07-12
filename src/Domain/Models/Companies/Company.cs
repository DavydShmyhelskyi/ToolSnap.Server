namespace Domain.Models.Companies
{
    public class Company
    {
        public CompanyId Id { get; }
        public string Name { get; private set; }
        public DateTime CreatedAt { get; }

        private Company(CompanyId id, string name, DateTime createdAt)
        {
            Id = id;
            Name = name;
            CreatedAt = createdAt;
        }

        public static Company New(string name)
            => new(CompanyId.New(), name.Trim(), DateTime.UtcNow);

        public void Rename(string name) => Name = name.Trim();
    }
}
