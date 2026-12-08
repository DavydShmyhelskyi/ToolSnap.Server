using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;

namespace Infrastructure.Security;

/// <summary>
/// Шифрування персональних даних у базі (AES-256-GCM) та індекс для пошуку за
/// ними (HMAC-SHA256). Обидва ключі приходять із конфігурації й у базі не лежать.
/// </summary>
public sealed class PersonalDataProtector
{
    // Номер версії дозволить колись замінити ключ, не гадаючи, чим що зашифровано.
    private const string Prefix = "enc:v1:";
    private const int KeySize = 32;
    private const int NonceSize = 12;
    private const int TagSize = 16;

    private readonly byte[] _key;
    private readonly byte[] _lookupKey;

    public PersonalDataProtector(byte[] key, byte[] lookupKey)
    {
        if (key.Length != KeySize || lookupKey.Length != KeySize)
            throw new InvalidOperationException($"Ключі шифрування мають бути по {KeySize} байти.");

        _key = key;
        _lookupKey = lookupKey;
    }

    public static PersonalDataProtector FromConfiguration(IConfiguration configuration) =>
        new(Read(configuration, "Encryption:Key"), Read(configuration, "Encryption:LookupKey"));

    private static byte[] Read(IConfiguration configuration, string name)
    {
        var value = configuration[name];
        if (string.IsNullOrWhiteSpace(value))
            throw new InvalidOperationException(
                $"Не задано {name} (32 байти в base64). Див. docs/security.md.");

        try
        {
            return Convert.FromBase64String(value);
        }
        catch (FormatException)
        {
            throw new InvalidOperationException($"{name} має бути в base64.");
        }
    }

    public string Protect(string value)
    {
        var plain = Encoding.UTF8.GetBytes(value);
        var data = new byte[NonceSize + TagSize + plain.Length];
        var nonce = data.AsSpan(0, NonceSize);
        RandomNumberGenerator.Fill(nonce);

        using var aes = new AesGcm(_key, TagSize);
        aes.Encrypt(nonce, plain, data.AsSpan(NonceSize + TagSize), data.AsSpan(NonceSize, TagSize));

        return Prefix + Convert.ToBase64String(data);
    }

    /// <remarks>Значення без префікса — ще не зашифроване, повертається як є.</remarks>
    public string Unprotect(string stored)
    {
        if (!stored.StartsWith(Prefix, StringComparison.Ordinal))
            return stored;

        var data = Convert.FromBase64String(stored[Prefix.Length..]);
        var plain = new byte[data.Length - NonceSize - TagSize];

        try
        {
            using var aes = new AesGcm(_key, TagSize);
            aes.Decrypt(data.AsSpan(0, NonceSize), data.AsSpan(NonceSize + TagSize),
                data.AsSpan(NonceSize, TagSize), plain);
        }
        catch (AuthenticationTagMismatchException exception)
        {
            throw new InvalidOperationException(
                "Не вдалося розшифрувати дані: Encryption:Key не той, яким їх зашифровано.", exception);
        }

        return Encoding.UTF8.GetString(plain);
    }

    /// <summary>Той самий вхід — той самий результат, без урахування регістру.</summary>
    public string Lookup(string value) => Convert.ToHexStringLower(
        HMACSHA256.HashData(_lookupKey, Encoding.UTF8.GetBytes(value.Trim().ToLowerInvariant())));
}
