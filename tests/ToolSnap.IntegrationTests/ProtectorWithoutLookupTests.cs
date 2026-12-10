using Infrastructure.Security;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace ToolSnap.IntegrationTests;

/// <summary>Сервісу сповіщень досить Encryption:Key: він розшифровує FID, але не шукає.</summary>
public class ProtectorWithoutLookupTests
{
    private static IConfiguration Config(string? lookupKey) => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Encryption:Key"] = TestDatabase.EncryptionKey,
            ["Encryption:LookupKey"] = lookupKey
        }).Build();

    [Fact]
    public void Without_lookup_key_data_written_by_the_api_is_still_readable()
    {
        var api = PersonalDataProtector.FromConfiguration(Config(TestDatabase.LookupKey));
        var worker = PersonalDataProtector.FromConfigurationLookupOptional(Config(null));

        var stored = api.Protect("fid-123");

        Assert.Equal("fid-123", worker.Unprotect(stored));
    }

    [Fact]
    public void Without_lookup_key_search_fails_loudly()
    {
        var worker = PersonalDataProtector.FromConfigurationLookupOptional(Config(null));

        Assert.Throws<InvalidOperationException>(() => worker.Lookup("a@b.c"));
    }

    [Fact]
    public void Api_still_requires_the_lookup_key()
        => Assert.Throws<InvalidOperationException>(() => PersonalDataProtector.FromConfiguration(Config(null)));

    [Fact]
    public void With_lookup_key_optional_mode_matches_the_api()
    {
        var api = PersonalDataProtector.FromConfiguration(Config(TestDatabase.LookupKey));
        var worker = PersonalDataProtector.FromConfigurationLookupOptional(Config(TestDatabase.LookupKey));

        Assert.Equal(api.Lookup("a@b.c"), worker.Lookup("a@b.c"));
    }
}
