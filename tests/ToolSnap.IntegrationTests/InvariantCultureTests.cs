using System.Globalization;
using Api.Modules;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace ToolSnap.IntegrationTests;

public class CultureProbeDto
{
    public decimal Liters { get; set; }
    public DateTime FueledAt { get; set; }
}

[ApiController]
[Route("culture-probe")]
public class CultureProbeController : ControllerBase
{
    [HttpPost]
    public IActionResult Form([FromForm] CultureProbeDto dto) => Ok(Echo(dto.Liters, dto.FueledAt));

    [HttpGet]
    public IActionResult Query([FromQuery] decimal liters, [FromQuery] DateTime fueledAt) => Ok(Echo(liters, fueledAt));

    // Відповідь теж форматується поточною культурою запиту.
    private static string Echo(decimal liters, DateTime fueledAt) =>
        $"{liters * 2}|{fueledAt.ToUniversalTime().Month}|{CultureInfo.CurrentCulture.Name}";
}

// Культура потоку — глобальний стан процесу, тому ці тести не йдуть паралельно з іншими.
[CollectionDefinition("culture", DisableParallelization = true)]
public sealed class CultureCollection;

// Числа й дати у формі та рядку запиту розбираються однаково за будь-якої локалі ОС.
[Collection("culture")]
public sealed class InvariantCultureTests
{
    private static async Task<(int Status, string Body)> SendAsync(bool invariant, bool form)
    {
        var originalDefault = CultureInfo.DefaultThreadCurrentCulture;
        var originalUi = CultureInfo.DefaultThreadCurrentUICulture;

        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddControllers().AddApplicationPart(typeof(CultureProbeController).Assembly);

        await using var app = builder.Build();
        if (invariant)
            app.UseInvariantCulture();
        app.MapControllers();

        try
        {
            // Сервер з українською локаллю: десятковий роздільник — кома.
            CultureInfo.DefaultThreadCurrentCulture = new CultureInfo("uk-UA");
            CultureInfo.DefaultThreadCurrentUICulture = new CultureInfo("uk-UA");

            await app.StartAsync();
            var address = app.Services.GetRequiredService<IServer>()
                .Features.Get<IServerAddressesFeature>()!.Addresses.First();

            using var client = new HttpClient { BaseAddress = new Uri(address) };
            using var response = form
                ? await client.PostAsync("culture-probe", new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["Liters"] = "45.5",
                    ["FueledAt"] = "2026-03-04T10:00:00Z"
                }))
                : await client.GetAsync("culture-probe?liters=45.5&fueledAt=2026-03-04T10:00:00Z");

            return ((int)response.StatusCode, await response.Content.ReadAsStringAsync());
        }
        finally
        {
            await app.StopAsync();
            CultureInfo.DefaultThreadCurrentCulture = originalDefault;
            CultureInfo.DefaultThreadCurrentUICulture = originalUi;
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task DotDecimalAndIsoDate_AreParsedOnUkrainianServer(bool form)
    {
        var (status, body) = await SendAsync(invariant: true, form);

        Assert.Equal(200, status);
        // 45.5 * 2 = 91 (а не 910 чи помилка), місяць — березень, культура запиту інваріантна.
        Assert.Equal("91.0|3|", body);
    }

    // Контроль: без UseInvariantCulture форма з крапкою на такій локалі не проходить.
    [Fact]
    public async Task WithoutTheModule_FormWithDotDecimalIsRejected()
    {
        var (status, body) = await SendAsync(invariant: false, form: true);

        Assert.False(status == 200 && body.StartsWith("91,0|", StringComparison.Ordinal) is false && body.StartsWith("91", StringComparison.Ordinal),
            $"очікувалась помилка розбору, отримано {status}: {body}");
        Assert.NotEqual("91.0|3|", body);
    }
}
