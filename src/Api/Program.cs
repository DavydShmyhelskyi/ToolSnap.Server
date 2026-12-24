using System.Text;
using Api.Modules;
using Api.Security;
using Application;
using Application.Common.Settings;
using Infrastructure;
using ToolSnap.Detection;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;

// Healthcheck у docker compose: процес лише опитує сам себе й виходить.
if (await HealthModule.TryRunHealthProbeAsync(args) is { } probe)
    return probe;

var builder = WebApplication.CreateBuilder(args);
builder.AddApiLogging();

// Services
builder.Services.SetupServices(builder.Configuration);
builder.Services.AddApplicationServices();
builder.Services.AddInfrastructureServices(builder.Configuration);

// JWT Authentication Configuration
var jwtSettings = builder.Configuration.GetSection(JwtSettings.SectionName).Get<JwtSettings>();

// Порожній чи короткий секрет підпису токенів — це вразливість; краще не стартувати.
if (string.IsNullOrWhiteSpace(jwtSettings?.Secret) || jwtSettings.Secret.Length < 32)
    throw new InvalidOperationException(
        "Не задано Jwt:Secret (не менше 32 символів). Див. README, розділ «Секрети для розробки».");

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
.AddJwtBearer(options =>
{
    options.SaveToken = true;
    options.RequireHttpsMetadata = !builder.Environment.IsDevelopment();
    options.Events = new JwtBearerEvents { OnTokenValidated = SessionValidation.ValidateAsync };
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        ValidIssuer = jwtSettings!.Issuer,
        ValidAudience = jwtSettings.Audience,
        IssuerSigningKey = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes(jwtSettings.Secret)),
        ClockSkew = TimeSpan.Zero
    };
});

builder.Services.AddSingleton(new Application.Common.Settings.AdminLoginSettings
{
    // Типово пароль у панель дозволено скрізь; «false» лишає тільки вхід через застосунок.
    AllowPassword = builder.Configuration.GetValue<bool?>("AdminLogin:AllowPassword") ?? true
});
builder.Services.AddSingleton(provider => new Application.Common.Security.LoginAttempts(
    provider.GetRequiredService<IConfiguration>().GetSection("Login")
        .Get<Application.Common.Security.LoginAttemptSettings>() ?? new()));
builder.Services.AddAuthorization(options => options.AddToolSnapPolicies());
builder.Services.AddTransient<Microsoft.AspNetCore.Authentication.IClaimsTransformation, Api.Security.RequestClaims>();
builder.Services.AddToolSnapRateLimits();
builder.Services.AddResponseTransport();
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddHttpContextAccessor();
builder.Services.AddDetection(builder.Configuration);
// Як і розсилка: черга розпізнавання обробляється в API, якщо немає окремого сервісу.
if (ConfigureInfrastructureServices.BackgroundJobsInProcess(builder.Configuration))
    builder.Services.AddDetectionProcessor();
builder.Services.AddHostedService<Api.Services.PhotoCheckJob>();
builder.Services.AddApiHealthChecks();

var app = builder.Build();

// Поза розробкою постачальник log означає, що листи не доходять ні до кого: про це має бути видно
// одразу, а не лише зі скарги «лист не прийшов».
if (!app.Environment.IsDevelopment() && !app.Services.GetRequiredService<EmailSettings>().UsesSmtp)
    app.Logger.LogWarning(
        "УВАГА: листи НЕ надсилаються (Email:Provider=log). Для справжніх листів задайте Email:Provider=smtp (docs/email.md).");

// Swagger
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// DB init
await app.InitialiseDatabaseAsync();

// Номер запиту має отримати кожна відповідь, тому перед усім іншим.
app.UseRequestLogging();

// Числа й дати не залежать від локалі сервера
app.UseInvariantCulture();
app.UseResponseTransport();

// Поза розробкою — лише HTTPS. Локально лишається HTTP для телефона через adb reverse.
if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

// CORS. Cookie з іншого походження браузер приймає лише від явно названих адрес
// (Cors:AdminOrigins) — потрібно, коли панель живе на окремому піддомені.
var adminOrigins = app.Configuration.GetSection("Cors:AdminOrigins").Get<string[]>() ?? [];
app.UseCors(policy =>
{
    if (adminOrigins.Length > 0)
        policy.WithOrigins(adminOrigins).AllowCredentials();
    else
        policy.AllowAnyOrigin();

    policy.AllowAnyMethod()
        .AllowAnyHeader()
        .WithExposedHeaders("Content-Range", "Content-Type", RequestLogging.Header);
});

app.UseRateLimiter();

// IMPORTANT: Order matters!
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapApiHealth();

app.Run();
return 0;

public partial class Program { }
