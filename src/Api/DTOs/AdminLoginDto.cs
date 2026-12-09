namespace Api.DTOs
{
    public record AdminLoginStartedDto(Guid RequestId, string Code, string Secret, DateTime ExpiresAt);

    public record AdminLoginCompleteDto(Guid RequestId, string Secret);

    public record AdminLoginLookupDto(string Code);

    public record AdminLoginInfoDto(Guid RequestId, string Browser, DateTime RequestedAt, DateTime ExpiresAt);

    public record AdminLoginPendingDto(string Status);
}
