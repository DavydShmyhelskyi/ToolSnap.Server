namespace Application.Common.Interfaces
{
    // Resolved per request from the JWT "company_id" claim. Guid.Empty when the
    // request carries no tenant (anonymous or pre-tenancy token) - the global
    // query filter then matches nothing (deny by default).
    public interface ICurrentTenant
    {
        Guid CompanyId { get; }
        bool IsolationDisabled { get; }
    }

    // System-only escape hatch for background jobs that legitimately scan all
    // tenants (e.g. DeadlineCheckerJob). Never expose to request handling.
    public interface ITenantControl
    {
        void DisableIsolation();

        /// <summary>
        /// Компанія для запиту без токена доступу, коли особу вже доведено іншим
        /// способом (токен оновлення вимкненого пристрою).
        /// </summary>
        void UseCompany(Guid companyId);
    }
}
