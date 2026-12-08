namespace Domain.Models.Users
{
    public record UserSessionId(Guid Value)
    {
        public static UserSessionId New() => new(Guid.NewGuid());
        public override string ToString() => Value.ToString();
    }
}
