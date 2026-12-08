using System.Net;
using System.Net.Http.Json;
using Api.DTOs;
using Xunit;

namespace ToolSnap.IntegrationTests.Http;

[Collection(ApiCollection.Name)]
public class DictionaryTests(ApiFactory factory)
{
    private static string Unique() => $"d-{Guid.NewGuid():N}";

    private static async Task<List<BrandDto>> BrandsAsync(HttpClient client)
        => await (await client.GetAsync("brands")).ReadAsync<List<BrandDto>>();

    [Fact]
    public async Task Company_entries_are_private_and_system_entries_are_shared()
    {
        var a = await TestCompany.RegisterAsync(factory);
        var b = await TestCompany.RegisterAsync(factory);
        var title = Unique();

        var created = await (await a.Client.PostAsJsonAsync("brands", new CreateBrandDto(title)))
            .ReadAsync<BrandDto>();
        var foreignRename = await b.Client.PutAsJsonAsync($"brands/{created.Id}", new UpdateBrandDto(Unique()));
        var foreignDelete = await b.Client.DeleteAsync($"brands/{created.Id}");
        var sameTitle = await b.Client.PostAsJsonAsync("brands", new CreateBrandDto(title));

        Assert.False(created.IsSystem);
        Assert.Equal(HttpStatusCode.NotFound, foreignRename.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, foreignDelete.StatusCode);
        Assert.Equal(HttpStatusCode.Created, sameTitle.StatusCode);
        Assert.Single(await BrandsAsync(b.Client), x => x.Title == title);
        Assert.DoesNotContain(await BrandsAsync(b.Client), x => x.Id == created.Id);
        Assert.Contains(await BrandsAsync(b.Client), x => x is { Title: "bosch", IsSystem: true });
    }

    [Fact]
    public async Task Company_cannot_change_or_shadow_a_system_entry()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var bosch = (await BrandsAsync(company.Client)).Single(x => x.Title == "bosch");
        var own = await (await company.Client.PostAsJsonAsync("brands", new CreateBrandDto(Unique())))
            .ReadAsync<BrandDto>();

        var rename = await company.Client.PutAsJsonAsync($"brands/{bosch.Id}", new UpdateBrandDto(Unique()));
        var delete = await company.Client.DeleteAsync($"brands/{bosch.Id}");
        var shadowByCreate = await company.Client.PostAsJsonAsync("brands", new CreateBrandDto(" BOSCH "));
        var shadowByRename = await company.Client.PutAsJsonAsync($"brands/{own.Id}", new UpdateBrandDto("Bosch"));
        var renameOwn = await company.Client.PutAsJsonAsync($"brands/{own.Id}", new UpdateBrandDto(Unique()));

        Assert.Equal(HttpStatusCode.Forbidden, rename.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, delete.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, shadowByCreate.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, shadowByRename.StatusCode);
        Assert.Equal(HttpStatusCode.OK, renameOwn.StatusCode);
    }

    [Fact]
    public async Task App_developer_edits_system_entries_but_not_the_ones_code_relies_on()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var developer = await company.LoginAsync(ApiFactory.AppDeveloperEmail);

        var created = await (await developer.PostAsJsonAsync("brands", new CreateBrandDto(Unique())))
            .ReadAsync<BrandDto>();
        var generic = (await BrandsAsync(developer)).Single(x => x.Title == "generic");
        var statuses = await (await developer.GetAsync("tool-statuses")).ReadAsync<List<ToolStatusDto>>();

        var deleteGeneric = await developer.DeleteAsync($"brands/{generic.Id}");
        var deleteStatus = await developer.DeleteAsync(
            $"tool-statuses/{statuses.Single(s => s.Title == "доступний").Id}");
        var deleteOwn = await developer.DeleteAsync($"brands/{created.Id}");

        Assert.True(created.IsSystem);
        Assert.Equal(HttpStatusCode.Conflict, deleteGeneric.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, deleteStatus.StatusCode);
        Assert.True(deleteOwn.IsSuccessStatusCode);
    }
}
