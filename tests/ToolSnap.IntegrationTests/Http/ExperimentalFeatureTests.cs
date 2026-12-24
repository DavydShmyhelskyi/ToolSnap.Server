using System.Net.Http.Json;
using Api.DTOs;
using Application.Entities.Sync;
using Domain.Models.Evidence;
using Domain.Models.Modules;
using Xunit;

namespace ToolSnap.IntegrationTests.Http;

/// <summary>Контури камери й QR: компанія вмикає їх сама, вимкнена функція нічого не губить.</summary>
[Collection(ApiCollection.Name)]
public class ExperimentalFeatureTests(ApiFactory factory)
{
    private static readonly byte[] Pixel = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");

    private static async Task<SyncResponseDto> SyncAsync(HttpClient client, params SyncActionDto[] actions) =>
        await (await client.PostAsJsonAsync("sync", new SyncRequestDto(null, actions))).ReadAsync<SyncResponseDto>();

    private static async Task SetAsync(HttpClient client, string module, bool enabled) =>
        (await client.PutAsJsonAsync($"modules/{module}", new SetCompanyModuleDto(enabled))).EnsureSuccessStatusCode();

    [Fact]
    public async Task Both_are_off_until_the_company_turns_them_on()
    {
        var company = await TestCompany.RegisterAsync(factory);

        var modules = await (await company.Client.GetAsync("modules")).ReadAsync<List<CompanyModuleDto>>();

        Assert.Equal([ModuleNames.CameraContours, ModuleNames.ToolQr],
            modules.Where(m => m.Experimental).Select(m => m.Module));
        Assert.DoesNotContain(modules, m => m.Enabled);
    }

    [Fact]
    public async Task Without_contours_the_phone_gets_no_outlines_but_keeps_the_required_sides()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var (_, worker) = await company.AddUserAsync("worker");
        var category = (await (await company.Client.GetAsync("vehicle-categories"))
            .ReadAsync<List<VehicleCategoryDto>>())[0].Id;
        (await company.Client.PutAsJsonAsync($"contours/vehicle-categories/{category}",
            new SetCategoryContoursDto(["front"], null))).EnsureSuccessStatusCode();

        var off = (await SyncAsync(worker)).Contours!;
        Assert.Empty(off.Contours);
        Assert.Empty(off.Choices);
        Assert.Equal(["front"], off.Rules.Single(r => r.VehicleCategoryId == category).Sides);

        await SetAsync(company.Client, ModuleNames.CameraContours, true);
        var on = (await SyncAsync(worker)).Contours!;
        Assert.NotEmpty(on.Contours);
        Assert.NotEmpty(on.Choices);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task A_scanned_action_is_done_either_way_but_counts_as_scanned_only_with_qr(bool enabled, bool manual)
    {
        var company = await TestCompany.RegisterAsync(factory);
        var (_, worker) = await company.AddUserAsync("worker");
        await SetAsync(company.Client, ModuleNames.ToolQr, enabled);
        async Task<Guid> IdOfAsync(string list, string title) =>
            (await (await company.Client.GetAsync(list)).ReadAsync<List<ToolTypeDto>>()).Single(x => x.Title == title).Id;
        var location = (await (await company.Client.PostAsJsonAsync("locations", new CreateLocationDto(
            "Склад", await IdOfAsync("location-types", "склад"), null, 50, 30))).ReadAsync<LocationDto>()).Id;
        var tool = (await (await company.Client.PostAsJsonAsync("tools", new CreateToolDto(
            await IdOfAsync("tool-types", "дриль"), null, null, await IdOfAsync("tool-statuses", "доступний"),
            $"sn-{Guid.NewGuid():N}"[..12], 100m))).ReadAsync<ToolDto>()).Id;

        var answer = (await SyncAsync(worker, new SyncActionDto(Guid.NewGuid(), SyncActionTypes.ToolTake,
            DateTime.UtcNow, null,
            new SyncActionData { ToolId = tool, LocationId = location, ViaQr = true, Latitude = 50, Longitude = 30 },
            [new SyncFileDto("photo", "p.png", "image/png", Convert.ToBase64String(Pixel))]))).Results.Single();

        Assert.Equal("applied", answer.Status);
        var flags = await (await company.Client.GetAsync("attention-flags")).ReadAsync<List<AttentionFlagDto>>();
        Assert.Equal(manual, flags.Any(f => f.Code == AttentionCodes.Manual));
    }
}
