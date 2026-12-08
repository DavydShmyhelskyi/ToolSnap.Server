using System.Security.Cryptography;
using System.Text;

namespace Application.Common
{
    public static class SessionTokens
    {
        /// <summary>Токен випадковий і довгий, тому досить звичайного SHA-256 без солі.</summary>
        public static string Hash(string token) =>
            Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
    }
}
