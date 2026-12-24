namespace Api.DTOs
{
    /// <param name="Module">
    /// <c>work_time</c>, <c>work_report</c>, <c>tool_rental</c>; експериментальні — <c>camera_contours</c>, <c>tool_qr</c>.
    /// </param>
    public record CompanyModuleDto(string Module, bool Enabled, DateTime? EnabledAt, bool Experimental);

    public record SetCompanyModuleDto(bool Enabled);
}
