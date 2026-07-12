namespace Domain.Models
{
    // Marker for tenant-scoped entities. Plain Guid (not a typed id record) so the
    // DbContext can apply the global tenant filter and write-stamping generically.
    public interface ITenantOwned
    {
        Guid CompanyId { get; set; }
    }
}
