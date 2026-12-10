namespace Api.DTOs
{
    /// <param name="Module"><c>work_time</c>, <c>work_report</c> або <c>tool_rental</c>.</param>
    public record CompanyModuleDto(string Module, bool Enabled, DateTime? EnabledAt);

    public record SetCompanyModuleDto(bool Enabled);
}
