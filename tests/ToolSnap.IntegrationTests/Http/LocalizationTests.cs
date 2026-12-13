using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Api.DTOs;
using Application.Common.Interfaces.Services;
using Application.Common.Localization;
using Domain.Models.Users;
using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace ToolSnap.IntegrationTests.Http;

/// <summary>Мови, словники з версією, коди помилок і мова отримувача push.</summary>
[Collection(ApiCollection.Name)]
public class LocalizationTests(ApiFactory factory)
{
    [Fact]
    public async Task The_dictionary_is_versioned_and_an_unchanged_one_is_not_sent_again()
    {
        var client = factory.CreateClient();

        var first = await client.GetAsync("translations/en");
        var dictionary = await first.ReadAsync<TranslationsDto>();
        var request = new HttpRequestMessage(HttpMethod.Get, "translations/en");
        request.Headers.TryAddWithoutValidation("If-None-Match", first.Headers.ETag!.Tag);
        var again = await client.SendAsync(request);
        var unknown = await client.GetAsync("translations/fr");

        Assert.Equal(HttpStatusCode.NotModified, again.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        // Системні довідники перекладаються за ідентифікатором.
        Assert.Contains("drill", dictionary.Entries.Values);
        // Службові моделі та вбудовані контури теж системні.
        Assert.Contains("drill (generic)", dictionary.Entries.Values);
        Assert.Contains("generic frame", dictionary.Entries.Values);
        // Службову назву «generic <категорія>» перекладено, назви компаній лишаються як є.
        Assert.True(SystemDictionaryNames.TryEnglish("generic напівпричіп", out var trailer));
        Assert.Equal("generic semi-trailer", trailer);
        Assert.False(SystemDictionaryNames.TryEnglish("generic моя назва", out _));
    }

    [Fact]
    public async Task Only_the_developer_edits_translations_and_they_override()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var developer = await company.LoginAsync(ApiFactory.AppDeveloperEmail);
        var key = $"key.{Guid.NewGuid():N}";

        var byOwner = await company.Client.PutAsJsonAsync("translations/en", new SetTranslationDto(key, "owner"));
        var before = await (await developer.GetAsync("translations/en")).ReadAsync<TranslationsDto>();
        (await developer.PutAsJsonAsync("translations/en", new SetTranslationDto(key, "Hello")))
            .EnsureSuccessStatusCode();
        var after = await (await developer.GetAsync("translations/en")).ReadAsync<TranslationsDto>();
        (await developer.DeleteAsync($"translations/en?key={key}")).EnsureSuccessStatusCode();

        Assert.Equal(HttpStatusCode.Forbidden, byOwner.StatusCode);
        Assert.Equal("Hello", after.Entries[key]);
        Assert.NotEqual(before.Version, after.Version);
    }

    [Fact]
    public async Task The_chosen_language_is_kept_in_the_profile_and_used_for_push()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var (user, worker) = await company.AddUserAsync("worker");

        (await company.Client.PutAsJsonAsync("auth/company-language", new SetCompanyLanguageDto("en")))
            .EnsureSuccessStatusCode();
        var inherited = await LanguageOfAsync(user.Id);
        (await worker.PutAsJsonAsync("auth/preferences", new SetPreferencesDto("uk", "dark", "#112233")))
            .EnsureSuccessStatusCode();
        var preferences = await (await worker.GetAsync("auth/preferences")).ReadAsync<PreferencesDto>();
        var wrong = await worker.PutAsJsonAsync("auth/preferences", new SetPreferencesDto("de"));
        var byWorker = await worker.PutAsJsonAsync("auth/company-language", new SetCompanyLanguageDto("uk"));

        Assert.Equal("en", inherited);
        Assert.Equal(new PreferencesDto("uk", "dark", "#112233", "en"), preferences);
        Assert.Equal("uk", await LanguageOfAsync(user.Id));
        Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, byWorker.StatusCode);
        Assert.StartsWith("Return by ", NotificationTexts.DeadlineBody("en", "a", "b"));
        Assert.Equal("Час повертати інструмент", NotificationTexts.DeadlineTitle(null));
    }

    [Fact]
    public async Task A_refusal_carries_a_code_next_to_the_fallback_text()
    {
        var company = await TestCompany.RegisterAsync(factory);

        var response = await company.Client.PatchAsJsonAsync(
            $"tool-assignments/{Guid.NewGuid()}/cancel", new CancelToolAssignmentDto("x"));
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("tool_assignment_not_found", body.GetProperty("code").GetString());
        Assert.NotEmpty(body.GetProperty("message").GetString()!);
    }

    [Fact]
    public async Task Refusals_written_as_text_also_carry_a_code_and_parameters()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var (_, worker) = await company.AddUserAsync("worker");

        var plain = await company.Client.PutAsJsonAsync("auth/preferences", new SetPreferencesDto("de"));
        var forbidden = await worker.GetAsync($"tool-valuations/worker/{Guid.NewGuid()}");

        var body = await plain.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("language_unknown", body.GetProperty("code").GetString());
        Assert.Equal(JsonValueKind.Object, body.GetProperty("params").ValueKind);
        var problem = await forbidden.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        Assert.Equal("own_account_only", problem.GetProperty("code").GetString());
    }

    [Fact]
    public async Task A_developer_reads_the_request_push_in_their_language()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var developer = await company.LoginAsync(ApiFactory.AppDeveloperEmail);
        (await developer.PutAsJsonAsync("auth/preferences", new SetPreferencesDto("en"))).EnsureSuccessStatusCode();
        try
        {
            var form = new MultipartFormDataContent
            {
                { new StringContent("urgent"), "Type" },
                { new StringContent($"help {Guid.NewGuid():N}"), "Text" }
            };
            var created = await (await company.Client.PostAsync("developer-requests", form))
                .ReadAsync<DeveloperRequestDto>();

            using var scope = factory.Services.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var titles = await context.NotificationOutbox.AsNoTracking()
                .Where(x => x.ReferenceId == created.Id).Select(x => x.Title).ToListAsync();
            Assert.Contains("Urgent request", titles);
        }
        finally
        {
            (await developer.PutAsJsonAsync("auth/preferences", new SetPreferencesDto("uk")))
                .EnsureSuccessStatusCode();
        }
    }

    private async Task<string> LanguageOfAsync(Guid userId)
    {
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IUserLanguage>()
            .OfAsync(new UserId(userId), CancellationToken.None);
    }
}
