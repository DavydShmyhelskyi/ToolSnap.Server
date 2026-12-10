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
    private readonly byte[]? _lookupKey;

    public PersonalDataProtector(byte[] key, byte[] lookupKey) : this(key, lookupKey, lookupOptional: false)
    {
    }

    /// <param name="lookupKey">
    /// <c>null</c> — лише шифрування й розшифрування (сервіс сповіщень: розшифрувати FID); пошук
    /// за <see cref="Lookup"/> тоді кидає виняток, а не мовчки рахує інший хеш.
    /// </param>
    private PersonalDataProtector(byte[] key, byte[]? lookupKey, bool lookupOptional)
    {
        if (lookupKey is null && !lookupOptional)
            throw new InvalidOperationException("Не задано ключ пошуку.");
        if (key.Length != KeySize || lookupKey is { Length: not KeySize })
            throw new InvalidOperationException($"Ключі шифрування мають бути по {KeySize} байти.");

        _key = key;
        _lookupKey = lookupKey;
    }

    /// <summary>Лише <c>Encryption:Key</c>, без ключа пошуку — для окремих сервісів.</summary>
    public static PersonalDataProtector WithoutLookup(byte[] key) => new(key, null, lookupOptional: true);

    public static PersonalDataProtector FromConfiguration(IConfiguration configuration) =>
        new(Read(configuration, "Encryption:Key"), Read(configuration, "Encryption:LookupKey"));

    /// <summary>
    /// Для окремих сервісів: <c>Encryption:LookupKey</c> необов'язковий. Задано — працює як
    /// <see cref="FromConfiguration"/>; ні — <see cref="WithoutLookup"/>.
    /// </summary>
    public static PersonalDataProtector FromConfigurationLookupOptional(IConfiguration configuration) =>
        string.IsNullOrWhiteSpace(configuration["Encryption:LookupKey"])
            ? WithoutLookup(Read(configuration, "Encryption:Key"))
            : FromConfiguration(configuration);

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
        HMACSHA256.HashData(_lookupKey ?? throw new InvalidOperationException(
            "Не задано Encryption:LookupKey: цей процес не шукає за зашифрованими даними."), Encoding.UTF8.GetBytes(value.Trim().ToLowerInvariant())));
}
