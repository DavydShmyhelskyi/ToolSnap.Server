namespace Domain.Models.Companies
{
    public sealed record CompanyId(Guid Value)
    {
        public static CompanyId Empty() => new(Guid.Empty);
        public static CompanyId New() => new(Guid.NewGuid());
        public override string ToString() => Value.ToString();
    }
}
