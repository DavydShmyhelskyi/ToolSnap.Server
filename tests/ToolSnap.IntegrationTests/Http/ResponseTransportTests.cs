using System.Net;
using System.Text.Json;
using Xunit;

namespace ToolSnap.IntegrationTests.Http;

/// <summary>Стиснення, довідники за ETag і порції, які вирізає база: дані ті самі, лише дешевші.</summary>
[Collection(ApiCollection.Name)]
public class ResponseTransportTests(ApiFactory factory)
{
    private static async Task<HttpResponseMessage> GetAsync(HttpClient client, string url, params (string, string)[] headers)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, url);
        foreach (var (name, value) in headers) request.Headers.TryAddWithoutValidation(name, value);
        return await client.SendAsync(request);
    }

    [Fact]
    public async Task Data_is_compressed_when_asked_and_secrets_never_are()
    {
        var client = (await TestCompany.RegisterAsync(factory)).Client;

        var plain = await GetAsync(client, "tool-types");
        var packed = await GetAsync(client, "tool-types", ("Accept-Encoding", "gzip"));
        var list = await GetAsync(client, "action-types?_from=0&_take=5", ("Accept-Encoding", "gzip"));
        var profile = await GetAsync(client, "auth/profile", ("Accept-Encoding", "gzip"));

        Assert.Empty(plain.Content.Headers.ContentEncoding);
        Assert.Equal(["gzip"], packed.Content.Headers.ContentEncoding);
        // Порція списку — теж, хоч і має Content-Range.
        Assert.Equal(["gzip"], list.Content.Headers.ContentEncoding);
        Assert.NotNull(list.Content.Headers.ContentRange);
        await using var unpacked = new System.IO.Compression.GZipStream(
            await packed.Content.ReadAsStreamAsync(), System.IO.Compression.CompressionMode.Decompress);
        Assert.Equal(await plain.Content.ReadAsStringAsync(), await new StreamReader(unpacked).ReadToEndAsync());
        Assert.Empty(profile.Content.Headers.ContentEncoding);
    }

    [Fact]
    public async Task An_unchanged_dictionary_is_not_sent_again()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var first = await GetAsync(company.Client, "brands");
        var tag = first.Headers.ETag!.ToString();

        var same = await GetAsync(company.Client, "brands", ("If-None-Match", tag));
        (await company.Client.PostAsync("brands", new StringContent($$"""{"title":"b-{{Guid.NewGuid():N}}"}""",
            System.Text.Encoding.UTF8, "application/json"))).EnsureSuccessStatusCode();
        var changed = await GetAsync(company.Client, "brands", ("If-None-Match", tag));
        var stranger = await GetAsync(factory.CreateClient(), "brands", ("If-None-Match", tag));

        Assert.Equal(HttpStatusCode.NotModified, same.StatusCode);
        Assert.Empty(await same.Content.ReadAsByteArrayAsync());
        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, stranger.StatusCode);
    }

    [Theory]
    [InlineData("tool-assignments", "takenAt")]
    [InlineData("tool-assignments?state=returned", "takenAt")]
    [InlineData("tool-assignments?state=issued", "takenAt")]
    [InlineData("tool-transfers", "initiatedAt")]
    [InlineData("vehicle-assignments", "takenAt")]
    [InlineData("fuel-logs", "fueledAt")]
    public async Task A_chunk_from_the_database_equals_the_slice_of_the_whole_list(string list, string sort)
    {
        var client = await ShowcaseTests.EnterAsync(await TestCompany.RegisterAsync(factory));
        // Зайвий параметр вимикає вирізання базою: ту саму порцію ріже ListChunkFilter.
        var url = $"{list}{(list.Contains('?') ? '&' : '?')}_from=1&_take=5&_sort={sort}&_order=DESC";

        var fast = await client.GetAsync(url);
        var slow = await client.GetAsync(url + "&unknown=1");

        string[] Keys(string body) => JsonDocument.Parse(body).RootElement.EnumerateArray()
            .Select(x => x.GetProperty(sort).GetString()!).ToArray();
        var rows = Keys(await fast.Content.ReadAsStringAsync());
        Assert.NotEmpty(rows);
        Assert.Equal(Keys(await slow.Content.ReadAsStringAsync()), rows);
        Assert.Equal(slow.Content.Headers.ContentRange!.ToString(), fast.Content.Headers.ContentRange!.ToString());
    }
}
