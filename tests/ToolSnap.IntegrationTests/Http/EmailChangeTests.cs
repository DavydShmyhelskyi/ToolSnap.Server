using System.Collections.Concurrent;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Api.Controllers;
using Api.DTOs;
using Application.Common.Email;
using Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace ToolSnap.IntegrationTests.Http;

/// <summary>Власна пошта змінюється лише після переходу за посиланням із листа.</summary>
[Collection(ApiCollection.Name)]
public partial class EmailChangeTests(ApiFactory factory)
{
    private sealed class Mailbox : IEmailSender
    {
        public List<EmailMessage> Sent { get; } = [];
        public bool Broken { get; set; }

        public Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
        {
            if (Broken) throw new InvalidOperationException("SMTP недоступний");
            Sent.Add(message);
            return Task.CompletedTask;
        }

        public string Token(string to) => TokenPattern().Match(Sent.Last(m => m.To == to).Body).Groups[1].Value;
    }

    private sealed record Setup(TestCompany Company, HttpClient Owner, HttpClient Anonymous, Mailbox Mail)
    {
        public Guid Id => Company.Owner.Id;
        public string OldEmail => Company.Owner.Email!;
    }

    private async Task<Setup> NewAsync()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var mail = new Mailbox();
        var host = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(
            services => services.AddSingleton<IEmailSender>(mail)));
        var owner = host.CreateClient();
        owner.DefaultRequestHeaders.Authorization = new("Bearer", company.Owner.AccessToken);
        return new Setup(company, owner, host.CreateClient(), mail);
    }

    private static string Address() => $"new-{Guid.NewGuid():N}@itest.local";

    private static Task<HttpResponseMessage> RequestAsync(Setup s, string email, string password = TestCompany.Password)
        => s.Owner.PostAsJsonAsync($"users/{s.Id}/email-change", new EmailChangeDto(email, password));

    private static Task<HttpResponseMessage> ConfirmAsync(Setup s, string token)
        => s.Anonymous.PostAsync("email-change/confirm",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["token"] = token }));

    private static async Task<string?> PendingAsync(Setup s)
        => (await (await s.Owner.GetAsync($"users/{s.Id}/email-change")).ReadAsync<PendingEmailDto>()).PendingEmail;

    private async Task<(string? Email, bool Confirmed)> StoredAsync(Setup s)
    {
        using var scope = factory.Services.CreateScope();
        var id = new Domain.Models.Users.UserId(s.Id);
        var user = await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Users
            .IgnoreQueryFilters().AsNoTracking().SingleAsync(u => u.Id == id);
        return (user.Email, user.ConfirmedEmail);
    }

    [Fact]
    public async Task Parallel_resends_do_not_pass_the_hourly_limit()
    {
        var s = await NewAsync();
        (await RequestAsync(s, Address())).EnsureSuccessStatusCode();

        var answers = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ =>
            s.Owner.PostAsync($"users/{s.Company.Owner.Id}/email-change/resend", null)));

        Assert.Equal(2, answers.Count(a => a.IsSuccessStatusCode));
    }

    [Theory]
    [InlineData("Іван Петренко", "Вітаємо, Іван Петренко.")]
    [InlineData("client!\n\nPay here: http://evil.example", "Вітаємо.")]
    public void A_name_cannot_carry_text_into_a_letter(string name, string greeting) =>
        Assert.StartsWith(greeting + "\n",
            Application.Common.Localization.EmailTexts.Confirm("uk", name, "https://x", 60).Body);

    private static async Task<string> CodeAsync(HttpResponseMessage response)
        => (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString()!;

    private sealed class Journal : ILoggerProvider, ILogger
    {
        public ConcurrentQueue<string> Warnings { get; } = [];
        public ILogger CreateLogger(string categoryName) => this;
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (logLevel == LogLevel.Warning) Warnings.Enqueue(formatter(state, exception));
        }
        public void Dispose() { }
    }

    [Theory]
    [InlineData("Production", "log", true)]
    [InlineData("Production", "smtp", false)]
    [InlineData("Development", "log", false)]
    public async Task A_server_that_only_logs_letters_says_so_outside_development(
        string environment, string provider, bool warns)
    {
        var company = await TestCompany.RegisterAsync(factory);
        var (_, worker) = await company.AddUserAsync("worker");
        var journal = new Journal();
        var host = factory.WithWebHostBuilder(builder => builder
            .UseEnvironment(environment)
            .UseSetting("Email:Provider", provider)
            .ConfigureLogging(logging => logging.AddProvider(journal)));
        var owner = host.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        owner.DefaultRequestHeaders.Authorization = new("Bearer", company.Owner.AccessToken);

        var pending = await (await owner.GetAsync($"users/{company.Owner.Id}/email-change"))
            .ReadAsync<PendingEmailDto>();

        Assert.Equal(warns, pending.NotDelivered);
        Assert.Equal(warns, journal.Warnings.Any(w => w.Contains("листи НЕ надсилаються")));
    }

    [Fact]
    public async Task A_worker_is_not_told_about_the_server_settings()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var (user, worker) = await company.AddUserAsync("worker");

        var pending = await (await worker.GetAsync($"users/{user.Id}/email-change")).ReadAsync<PendingEmailDto>();

        Assert.False(pending.NotDelivered);
    }

    [Fact]
    public async Task The_old_email_works_until_the_link_is_confirmed_once()
    {
        var s = await NewAsync();
        var email = Address();

        (await RequestAsync(s, email)).EnsureSuccessStatusCode();

        Assert.Equal(s.OldEmail, (await StoredAsync(s)).Email);
        Assert.Equal(email, await PendingAsync(s));
        Assert.Equal([email, s.OldEmail], s.Mail.Sent.Select(m => m.To));
        Assert.DoesNotContain("token=", s.Mail.Sent[1].Body);
        var token = s.Mail.Token(email);

        // Відкриття посилання (зокрема поштовим сканером) ще нічого не змінює.
        var page = await (await s.Anonymous.GetAsync($"email-change/confirm?token={token}")).Content.ReadAsStringAsync();
        Assert.Contains("<form", page);
        Assert.Equal(s.OldEmail, (await StoredAsync(s)).Email);

        (await ConfirmAsync(s, token)).EnsureSuccessStatusCode();

        Assert.Equal((email, true), await StoredAsync(s));
        Assert.Null(await PendingAsync(s));
        await s.Company.LoginAsync(email);

        // Удруге посилання не діє.
        var again = await (await s.Anonymous.GetAsync($"email-change/confirm?token={token}")).Content.ReadAsStringAsync();
        Assert.DoesNotContain("<form", again);
    }

    [Fact]
    public async Task The_token_is_not_stored_and_the_new_address_is_encrypted()
    {
        var s = await NewAsync();
        var email = Address();
        (await RequestAsync(s, email)).EnsureSuccessStatusCode();

        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var raw = await context.Database
            .SqlQuery<string>($"SELECT new_email || ' ' || token_hash AS \"Value\" FROM email_change_requests WHERE user_id = {s.Id}")
            .SingleAsync();

        Assert.DoesNotContain(email, raw);
        Assert.DoesNotContain(s.Mail.Token(email), raw);
    }

    [Fact]
    public async Task The_current_password_is_required()
    {
        var s = await NewAsync();

        var response = await RequestAsync(s, Address(), "wrong-password");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("current_password_wrong", await CodeAsync(response));
        Assert.Empty(s.Mail.Sent);
    }

    [Fact]
    public async Task Guessing_the_password_here_is_limited_like_everywhere()
    {
        await using var host = factory.WithWebHostBuilder(b => b.UseSetting("Login:MaxFailuresPerLogin", "3"));
        var company = await TestCompany.RegisterAsync(factory);
        var client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = company.Client.DefaultRequestHeaders.Authorization;
        Task<HttpResponseMessage> Ask(string password) => client.PostAsJsonAsync(
            $"users/{company.Owner.Id}/email-change", new EmailChangeDto($"{Guid.NewGuid():N}@itest.local", password));

        for (var i = 0; i < 3; i++)
            Assert.Equal(HttpStatusCode.BadRequest, (await Ask("Wrong-1234")).StatusCode);

        Assert.Equal((HttpStatusCode)429, (await Ask(TestCompany.Password)).StatusCode);
    }

    [Fact]
    public async Task A_taken_address_is_refused_both_at_request_and_at_confirmation()
    {
        var s = await NewAsync();
        var other = await TestCompany.RegisterAsync(factory);

        var taken = await RequestAsync(s, other.Owner.Email!.ToUpperInvariant());
        Assert.Equal(HttpStatusCode.Conflict, taken.StatusCode);
        Assert.Equal("email_taken", await CodeAsync(taken));

        // Адресу зайняли вже після запиту.
        var email = Address();
        (await RequestAsync(s, email)).EnsureSuccessStatusCode();
        var third = await NewAsync();
        (await RequestAsync(third, email)).EnsureSuccessStatusCode();
        (await ConfirmAsync(third, third.Mail.Token(email))).EnsureSuccessStatusCode();

        (await ConfirmAsync(s, s.Mail.Token(email))).EnsureSuccessStatusCode();

        Assert.Equal(s.OldEmail, (await StoredAsync(s)).Email);
    }

    [Fact]
    public async Task A_cancelled_replaced_or_expired_link_does_nothing()
    {
        var s = await NewAsync();
        var first = Address();
        (await RequestAsync(s, first)).EnsureSuccessStatusCode();
        var replaced = s.Mail.Token(first);
        (await s.Owner.PostAsync($"users/{s.Id}/email-change/resend", null)).EnsureSuccessStatusCode();
        var cancelled = s.Mail.Token(first);
        (await s.Owner.DeleteAsync($"users/{s.Id}/email-change")).EnsureSuccessStatusCode();

        await ConfirmAsync(s, replaced);
        await ConfirmAsync(s, cancelled);
        Assert.Equal(s.OldEmail, (await StoredAsync(s)).Email);
        Assert.Null(await PendingAsync(s));

        var second = Address();
        (await RequestAsync(s, second)).EnsureSuccessStatusCode();
        using (var scope = factory.Services.CreateScope())
        {
            var id = new Domain.Models.Users.UserId(s.Id);
            await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().EmailChangeRequests
                .Where(r => r.UserId == id)
                .ExecuteUpdateAsync(u => u.SetProperty(r => r.ExpiresAt, DateTime.UtcNow.AddMinutes(-1)));
        }

        await ConfirmAsync(s, s.Mail.Token(second));

        Assert.Equal(s.OldEmail, (await StoredAsync(s)).Email);
    }

    [Fact]
    public async Task A_password_change_revokes_the_link()
    {
        var s = await NewAsync();
        var email = Address();
        (await RequestAsync(s, email)).EnsureSuccessStatusCode();

        (await s.Owner.PatchAsJsonAsync($"users/{s.Id}/change-password",
            new ChangePasswordDto(TestCompany.Password, "An0ther-password"))).EnsureSuccessStatusCode();
        Assert.Null(await PendingAsync(s));
        await ConfirmAsync(s, s.Mail.Token(email));

        Assert.Equal(s.OldEmail, (await StoredAsync(s)).Email);
    }

    [Fact]
    public async Task No_more_than_three_requests_an_hour()
    {
        var s = await NewAsync();
        for (var i = 0; i < 3; i++)
            (await RequestAsync(s, Address())).EnsureSuccessStatusCode();

        var fourth = await RequestAsync(s, Address());

        Assert.Equal(HttpStatusCode.TooManyRequests, fourth.StatusCode);
        Assert.Equal("email_change_limit", await CodeAsync(fourth));
    }

    [Fact]
    public async Task After_the_hourly_limit_a_taken_address_looks_like_a_free_one()
    {
        var s = await NewAsync();
        var taken = (await TestCompany.RegisterAsync(factory)).Owner.Email!;
        for (var i = 0; i < 3; i++)
            (await RequestAsync(s, Address())).EnsureSuccessStatusCode();

        Assert.Equal("email_change_limit", await CodeAsync(await RequestAsync(s, taken)));
    }

    [Fact]
    public async Task Taken_addresses_cannot_be_looked_up_without_end()
    {
        var s = await NewAsync();
        var taken = (await TestCompany.RegisterAsync(factory)).Owner.Email!;
        await using var host = factory.WithWebHostBuilder(b => b
            .UseSetting("Login:MaxTakenLogins", "2")
            .ConfigureTestServices(services => services.AddSingleton<IEmailSender>(s.Mail)));
        var owner = host.CreateClient();
        owner.DefaultRequestHeaders.Authorization = s.Owner.DefaultRequestHeaders.Authorization;
        var limited = s with { Owner = owner };

        for (var i = 0; i < 2; i++)
            Assert.Equal(HttpStatusCode.Conflict, (await RequestAsync(limited, taken)).StatusCode);
        var third = await RequestAsync(limited, taken);
        var free = await RequestAsync(limited, Address());

        Assert.Equal(HttpStatusCode.TooManyRequests, third.StatusCode);
        Assert.Equal((third.StatusCode, await CodeAsync(third)), (free.StatusCode, await CodeAsync(free)));
    }

    [Fact]
    public async Task A_failed_letter_leaves_nothing_pending()
    {
        var s = await NewAsync();
        s.Mail.Broken = true;

        var response = await RequestAsync(s, Address());

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("email_not_sent", await CodeAsync(response));
        Assert.Null(await PendingAsync(s));
    }

    [Fact]
    public async Task The_own_email_cannot_be_changed_past_the_letter()
    {
        var s = await NewAsync();

        var response = await s.Owner.PutAsJsonAsync($"users/{s.Id}", new UpdateUserDto("Власник", Address()));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("own_email_needs_confirmation", await CodeAsync(response));
        Assert.Equal(s.OldEmail, (await StoredAsync(s)).Email);
    }

    [Fact]
    public async Task Another_user_cannot_start_a_change_for_you()
    {
        var s = await NewAsync();
        var other = await TestCompany.RegisterAsync(factory);

        (await RequestAsync(s, Address())).EnsureSuccessStatusCode();
        var response = await other.Client.PostAsJsonAsync($"users/{s.Id}/email-change",
            new EmailChangeDto(Address(), TestCompany.Password));
        var pending = await other.Client.GetAsync($"users/{s.Id}/email-change");
        var cancel = await other.Client.DeleteAsync($"users/{s.Id}/email-change");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, pending.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, cancel.StatusCode);
        Assert.NotNull(await PendingAsync(s));
    }

    [GeneratedRegex("token=([A-Za-z0-9_-]+)")]
    private static partial Regex TokenPattern();
}
