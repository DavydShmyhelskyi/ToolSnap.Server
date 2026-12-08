namespace Domain.Models.Users
{
    /// <summary>Звідки відкрито сесію: від цього залежать її тривалість і спосіб зберігання токена.</summary>
    public static class SessionClients
    {
        public const string Mobile = "mobile";
        public const string Admin = "admin";
    }
}
