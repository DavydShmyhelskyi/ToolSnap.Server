using Application.Common.Settings;

namespace Api.Security
{
    /// <summary>
    /// Токен оновлення адмін-панелі. Скрипти сторінки його не бачать, а з чужих
    /// сайтів браузер його не надсилає.
    /// </summary>
    public static class RefreshCookie
    {
        public const string Name = "toolsnap_refresh";

        private static CookieOptions Options(SessionSettings settings, DateTimeOffset? expires) => new()
        {
            HttpOnly = true,
            Secure = true,
            SameSite = SameSiteMode.Strict,
            Path = settings.CookiePath,
            Expires = expires,
            IsEssential = true
        };

        public static void Write(HttpResponse response, SessionSettings settings, string token, DateTime expiresAt) =>
            response.Cookies.Append(Name, token, Options(settings, expiresAt));

        public static void Delete(HttpResponse response, SessionSettings settings) =>
            response.Cookies.Delete(Name, Options(settings, null));
    }
}
