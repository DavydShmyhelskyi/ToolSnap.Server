namespace Application.Common.Interfaces.Services;

/// <summary>Чи ввімкнено модуль у компанії; результат тримається на час одного запиту.</summary>
public interface IModuleAccess
{
    Task<IReadOnlyList<string>> EnabledAsync(Guid companyId, CancellationToken cancellationToken);
    Task<bool> IsEnabledAsync(Guid companyId, string module, CancellationToken cancellationToken);
}
