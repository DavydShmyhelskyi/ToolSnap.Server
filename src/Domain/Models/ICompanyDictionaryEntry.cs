namespace Domain.Models
{
    /// <summary>
    /// Запис довідника, який буває системним (спільним для всіх компаній,
    /// <c>CompanyId = null</c>) або власним записом однієї компанії.
    /// </summary>
    public interface ICompanyDictionaryEntry
    {
        Guid? CompanyId { get; set; }
    }
}
