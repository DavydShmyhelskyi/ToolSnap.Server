using Application.Common.Interfaces;

namespace ToolSnap.Workers.Common;

/// <summary>
/// Компанія для фонового сервісу, де немає HTTP-запиту й токена. Типово —
/// <see cref="Guid.Empty"/>: глобальний фільтр нічого не покаже, доки завдання явно не
/// назве компанію (<see cref="UseCompany"/>) або системний прохід не вимкне ізоляцію.
/// </summary>
public sealed class WorkerTenant : ICurrentTenant, ITenantControl
{
    private Guid _company = Guid.Empty;

    public Guid CompanyId => _company;

    public bool IsolationDisabled { get; private set; }

    public void DisableIsolation() => IsolationDisabled = true;

    public void UseCompany(Guid companyId) => _company = companyId;
}
