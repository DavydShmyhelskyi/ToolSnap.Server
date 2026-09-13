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
    private const string ConnectionString =
        "Server=localhost;Port=5432;Database=toolsnap-db;User Id=postgres;Password=4321;TimeZone=UTC";

    // Пароль існує лише всередині транзакції цього тесту.
    private const string TestPassword = "IntegrationTest12345";

    private static readonly JwtSettings Jwt = new()
    {
        Secret = "IntegrationTestSecretKeyThatIsAtLeast32CharactersLong!",
        Issuer = "ToolSnapAPI",
        Audience = "ToolSnapClient",
        ExpirationMinutes = 15,
        RefreshTokenExpirationDays = 7,
    };

    private ApplicationDbContext _context = null!;
    private IDbContextTransaction _transaction = null!;
    private readonly SchemaConsistencyTests.StubTenant _tenant = new();
    private string _email = null!;

    public async Task InitializeAsync()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(ConnectionString)
            .UseSnakeCaseNamingConvention()
            .Options;

        _context = new ApplicationDbContext(options, _tenant);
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
        new UsersRepository(_context),
        new RolesQueries(_context),
        new JwtTokenGenerator(Jwt),
        Jwt);

    [Fact]
    public async Task Login_persists_refresh_token_to_database()
    {
        var result = await CreateHandler().Handle(
            new LoginCommand { Email = _email, Password = TestPassword },
            CancellationToken.None);

        var issuedToken = result.Match(
            Right: success => success.RefreshToken,
            Left: error => throw new Xunit.Sdk.XunitException($"Логін не мав падати: {error.GetType().Name}"));

        Assert.False(string.IsNullOrWhiteSpace(issuedToken));

        // Читаємо з БД повз кеш трекера: цікавить саме те, що записано.
        _context.ChangeTracker.Clear();

        var stored = await _context.Users
            .IgnoreQueryFilters()
            .AsNoTracking()
            .FirstAsync(u => u.Email == _email);

        Assert.Equal(issuedToken, stored.RefreshToken);
        Assert.NotNull(stored.RefreshTokenExpiryTime);

        // Термін життя — тиждень (Jwt:RefreshTokenExpirationDays).
        var expectedExpiry = DateTime.UtcNow.AddDays(Jwt.RefreshTokenExpirationDays);
        Assert.True(
            Math.Abs((stored.RefreshTokenExpiryTime!.Value - expectedExpiry).TotalMinutes) < 5,
            $"Очікували ~{expectedExpiry:u}, отримали {stored.RefreshTokenExpiryTime:u}");
    }

    [Fact]
    public async Task Refresh_after_login_rotates_token_and_keeps_session()
    {
        var loginResult = await CreateHandler().Handle(
            new LoginCommand { Email = _email, Password = TestPassword },
            CancellationToken.None);

        var firstToken = loginResult.Match(
            Right: success => success.RefreshToken,
            Left: error => throw new Xunit.Sdk.XunitException($"Логін не мав падати: {error.GetType().Name}"));

        _context.ChangeTracker.Clear();

        // Саме цей крок падав з 401 і викидав користувача на форму входу.
        var refreshHandler = new RefreshTokenCommandHandler(
            new UsersQueries(_context),
            new UsersRepository(_context),
            new RolesQueries(_context),
            new JwtTokenGenerator(Jwt),
            Jwt);

        var refreshResult = await refreshHandler.Handle(
            new RefreshTokenCommand { RefreshToken = firstToken },
            CancellationToken.None);

        var secondToken = refreshResult.Match(
            Right: success => success.RefreshToken,
            Left: error => throw new Xunit.Sdk.XunitException($"Оновлення сесії не мало падати: {error.GetType().Name}"));

        Assert.NotEqual(firstToken, secondToken);

        _context.ChangeTracker.Clear();

        var stored = await _context.Users
            .IgnoreQueryFilters()
            .AsNoTracking()
            .FirstAsync(u => u.Email == _email);

        // Ротація: у БД лежить новий токен, старий більше не діє.
        Assert.Equal(secondToken, stored.RefreshToken);
    }
}
