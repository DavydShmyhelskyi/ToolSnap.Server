using System.Net;
using System.Net.Http.Json;
using Api.DTOs;
using Infrastructure.Security;
using Npgsql;
using ToolSnap.IntegrationTests.Http;
using Xunit;

namespace ToolSnap.IntegrationTests;

[Collection(ApiCollection.Name)]
public class EncryptionTests(ApiFactory factory)
{
    private static async Task<(string Email, string? Fcm, string? Lookup)> RawAsync(Guid userId)
    {
        await using var connection = new NpgsqlConnection(await TestDatabase.ReadyAsync());
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "select u.email, d.fcm_token, u.email_lookup from users u left join user_devices d on d.user_id = u.id where u.id = @id", connection);
        command.Parameters.AddWithValue("id", userId);
        await using var reader = await command.ExecuteReaderAsync();
        Assert.True(await reader.ReadAsync());
        return (reader.GetString(0),
            reader.IsDBNull(1) ? null : reader.GetString(1),
            reader.IsDBNull(2) ? null : reader.GetString(2));
    }

    [Fact]
    public async Task Email_and_push_token_are_unreadable_in_the_database()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var sent = await company.Client.PatchAsJsonAsync($"users/{company.Owner.Id}/fcm-token",
            new SetUserFcmTokenDto("device-token-123"));
        Assert.True(sent.IsSuccessStatusCode);

        var raw = await RawAsync(company.Owner.Id);

        Assert.StartsWith("enc:v1:", raw.Email);
        Assert.DoesNotContain("@", raw.Email);
        Assert.StartsWith("enc:v1:", raw.Fcm);
        Assert.Equal(TestDatabase.Protector.Lookup(company.Owner.Email), raw.Lookup);
        Assert.Equal("device-token-123", TestDatabase.Protector.Unprotect(raw.Fcm!));
    }

    [Fact]
    public async Task Login_ignores_letter_case_and_an_email_cannot_be_registered_twice()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var shouting = company.Owner.Email.ToUpperInvariant();

        var login = await factory.CreateClient().PostAsJsonAsync("auth/login",
            new global::Api.DTOs.LoginDto(shouting, TestCompany.Password));
        var again = await factory.CreateClient().PostAsJsonAsync("auth/register",
            new RegisterDto("Друга спроба", shouting, TestCompany.Password));

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
    }

    [Fact]
    public void A_wrong_key_is_refused_instead_of_returning_rubbish()
    {
        var stored = TestDatabase.Protector.Protect("someone@example.com");
        var other = new PersonalDataProtector(
            Enumerable.Repeat((byte)7, 32).ToArray(), Enumerable.Repeat((byte)8, 32).ToArray());

        Assert.NotEqual(stored, TestDatabase.Protector.Protect("someone@example.com"));
        Assert.Throws<InvalidOperationException>(() => other.Unprotect(stored));
    }
}
