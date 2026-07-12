using Application.Common.Interfaces;

namespace Api.Services
{
    // Scoped per request. Tenant comes exclusively from the authenticated JWT's
    // company_id claim - never from client-supplied payload - so a caller cannot
    // impersonate another company. Absent/invalid claim => Guid.Empty => the
    // global query filter matches nothing (deny by default).
    public class CurrentTenant(IHttpContextAccessor httpContextAccessor) : ICurrentTenant, ITenantControl
    {
        public const string ClaimName = "company_id";

        private bool _isolationDisabled;

        public bool IsolationDisabled => _isolationDisabled;

        public Guid CompanyId =>
            Guid.TryParse(
                httpContextAccessor.HttpContext?.User?.FindFirst(ClaimName)?.Value,
                out var id)
                ? id
                : Guid.Empty;

        public void DisableIsolation() => _isolationDisabled = true;
    }
}
