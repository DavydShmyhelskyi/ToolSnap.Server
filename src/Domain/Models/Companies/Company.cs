namespace Domain.Models.Companies
{
    // Deviation from the strong-typed id convention: the tenant root uses a
    // plain Guid key so every ITenantOwned.CompanyId (also plain Guid) can be
    // a real foreign key configured generically in ApplicationDbContext.
    public class Company
    {
        public Guid Id { get; }
        public string Name { get; private set; }
        public DateTime CreatedAt { get; }

        /// <summary>Мова за замовчуванням для працівників компанії.</summary>
        public string LanguageCode { get; set; } = "uk";

        private Company(Guid id, string name, DateTime createdAt)
        {
            Id = id;
            Name = name;
            CreatedAt = createdAt;
        }

        public static Company New(string name)
            => new(Guid.NewGuid(), name.Trim(), DateTime.UtcNow);

        public void Rename(string name) => Name = name.Trim();
    }
}
