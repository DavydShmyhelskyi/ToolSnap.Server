using Application.Common;
using Application.Common.Interfaces.Services;
using Application.Common.Settings;
using Application.Entities.Authentication.Commands;
using Domain.Models.Companies;
using Domain.Models.Roles;
using Domain.Models.Users;
using Infrastructure.Authentication;
using Infrastructure.Persistence;
using Infrastructure.Persistence.Queries;
using Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Xunit;

namespace ToolSnap.IntegrationTests;

/// <summary>
/// Логін мусить зберігати refresh-токен у БД — інакше кожен наступний захід
/// на сайт вимагає повторного входу (сесія живе лише поки діє access-токен).
///
/// Тест проганяє справжній LoginCommandHandler з тими самими реалізаціями
/// запитів і репозиторію, що й застосунок: саме їхня взаємодія ламалась
/// (AsNoTracking → SaveChanges не бачив змін; спроба полагодити це через
/// UpdateAsync давала конфлікт двох екземплярів Role).
///
/// Усе виконується у транзакції, яку наприкінці відкочуємо.
/// </summary>
public sealed class LoginRefreshTokenTests : IAsyncLifetime
{
    // Пароль існує лише всередині транзакції цього тесту.
    private const string TestPassword = "IntegrationTest12345";

    private static readonly JwtSettings Jwt = new()
    {
        Secret = "IntegrationTestSecretKeyThatIsAtLeast32CharactersLong!",
        Issuer = "ToolSnapAPI",
        Audience = "ToolSnapClient",
        ExpirationMinutes = 15,
    };

    private static readonly SessionSettings Sessions = new();

    private ApplicationDbContext _context = null!;
    private IDbContextTransaction _transaction = null!;
    private readonly SchemaConsistencyTests.StubTenant _tenant = new();
    private string _email = null!;

    public async Task InitializeAsync()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(await TestDatabase.ReadyAsync())
            .UseSnakeCaseNamingConvention()
            .Options;

        _context = new ApplicationDbContext(options, _tenant, TestDatabase.Protector);
        _transaction = await _context.Database.BeginTransactionAsync();

        var company = Company.New($"itest-login-{Guid.NewGuid():N}");
        _context.Companies.Add(company);
        await _context.SaveChangesAsync();

        var role = await _context.Roles.FirstOrDefaultAsync(r => r.Title == "worker");
        if (role is null)
        {
            role = Role.New("worker");
            _context.Roles.Add(role);
            await _context.SaveChangesAsync();
        }

        _email = $"itest-{Guid.NewGuid():N}@toolsnap.local";

        var user = User.New("Тестовий користувач", _email, role.Id, TestPassword, isActive: true);
        user.CompanyId = company.Id;
        _context.Users.Add(user);
        await _context.SaveChangesAsync();

        // Далі хендлер має знайти користувача сам — у чистому стані трекера.
        _context.ChangeTracker.Clear();
    }

    public async Task DisposeAsync()
    {
        await _transaction.RollbackAsync();
        await _transaction.DisposeAsync();
        await _context.DisposeAsync();
    }

    private LoginCommandHandler CreateHandler() => new(
        new UsersQueries(_context),
        new RolesQueries(_context),
        new SessionIssuer(new UserSessionRepository(_context), new JwtTokenGenerator(Jwt), Sessions),
        new Infrastructure.Services.SubscriptionAccess(
            new SubscriptionRepository(_context), new Application.Common.Settings.SubscriptionSettings { Enforce = false }),
        new Application.Common.Settings.AdminLoginSettings { AllowPassword = true },
        new Application.Common.Security.LoginAttempts(new Application.Common.Security.LoginAttemptSettings()),
        Microsoft.Extensions.Logging.Abstractions.NullLogger<LoginCommandHandler>.Instance);

    private RefreshTokenCommandHandler CreateRefreshHandler() => new(
        new UsersQueries(_context),
        new UserSessionRepository(_context),
        new RolesQueries(_context),
        new JwtTokenGenerator(Jwt),
        Sessions);

    private async Task<string> LoginAsync() =>
        (await CreateHandler().Handle(
            new LoginCommand { Login = _email, Password = TestPassword }, CancellationToken.None))
        .Match(
            Right: success => success.RefreshToken,
            Left: error => throw new Xunit.Sdk.XunitException($"Логін не мав падати: {error.GetType().Name}"));

    private async Task<UserSession> StoredSessionAsync(string token)
    {
        // Читаємо з БД повз кеш трекера: цікавить саме те, що записано.
        _context.ChangeTracker.Clear();
        var hash = SessionTokens.Hash(token);
        return await _context.UserSessions.AsNoTracking().SingleAsync(s => s.TokenHash == hash);
    }

    [Fact]
    public async Task Login_persists_only_the_hash_of_the_refresh_token()
    {
        var token = await LoginAsync();

        var session = await StoredSessionAsync(token);

        Assert.NotEqual(token, session.TokenHash);
        Assert.Equal(SessionClients.Mobile, session.Client);
        var expected = DateTime.UtcNow.AddDays(Sessions.MobileDays);
        Assert.True(
            Math.Abs((session.ExpiresAt - expected).TotalMinutes) < 5,
            $"Очікували ~{expected:u}, отримали {session.ExpiresAt:u}");
    }

    [Fact]
    public async Task Refresh_after_login_rotates_token_and_keeps_session()
    {
        var firstToken = await LoginAsync();
        var first = await StoredSessionAsync(firstToken);
        _context.ChangeTracker.Clear();

        var secondToken = (await CreateRefreshHandler().Handle(
                new RefreshTokenCommand { RefreshToken = firstToken }, CancellationToken.None))
            .Match(
                Right: success => success.RefreshToken,
                Left: error => throw new Xunit.Sdk.XunitException(
                    $"Оновлення сесії не мало падати: {error.GetType().Name}"));

        Assert.NotEqual(firstToken, secondToken);
        Assert.Equal(first.Id, (await StoredSessionAsync(secondToken)).Id);
    }
}
