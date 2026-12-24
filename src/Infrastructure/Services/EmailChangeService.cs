using System.Buffers.Text;
using System.Net.Mail;
using System.Security.Cryptography;
using Application.Common;
using Application.Common.Email;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Services;
using Application.Common.Localization;
using Application.Common.Persistence;
using Application.Common.Settings;
using Domain.Models.Users;
using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Infrastructure.Services;

/// <summary>Зміна власної пошти: пароль, лист на нову адресу з одноразовим посиланням, лист на стару.</summary>
public class EmailChangeService(
    ApplicationDbContext context,
    EmailSettings settings,
    IEmailSender sender,
    IUserLanguage languages,
    ITenantControl tenant,
    Application.Common.Security.LoginAttempts attempts,
    ILogger<EmailChangeService> logger) : IEmailChange
{
    public async Task<PendingEmail?> PendingAsync(UserId userId, CancellationToken cancellationToken)
    {
        var request = await LatestAsync(userId, cancellationToken);
        var user = await UserAsync(userId, cancellationToken);
        // Після зміни пароля посилання не діє — тоді й «очікує підтвердження» не показуємо.
        return request is null || user is null || request.Stamp != Stamp(user)
            ? null
            : new PendingEmail(request.NewEmail, request.ExpiresAt);
    }

    public async Task<EmailChangeResult> RequestAsync(UserId userId, string newEmail, string currentPassword,
        string linkBase, CancellationToken cancellationToken)
    {
        var user = await UserAsync(userId, cancellationToken);
        if (user is null)
            return new EmailChangeResult(null, "Ви не можете змінювати цього користувача.", 403);
        // Спільний рахунок зі зміною пароля: інакше пароль можна було б підбирати тут.
        var key = $"password@{user.Id.Value}";
        if (!attempts.TryBegin(key, null))
            return new EmailChangeResult(null, "Забагато спроб. Спробуйте трохи пізніше.", 429);
        if (!user.VerifyPassword(currentPassword ?? ""))
            return new EmailChangeResult(null, "Неправильний чинний пароль.", 400);
        attempts.Succeeded(key, null);

        var email = newEmail?.Trim() ?? "";
        if (email.Length > 254 || !MailAddress.TryCreate(email, out var parsed) || parsed.Address != email)
            return new EmailChangeResult(null, "Вкажіть коректну пошту.", 400);
        if (string.Equals(email, user.Email, StringComparison.OrdinalIgnoreCase))
            return new EmailChangeResult(null, "Це вже ваша пошта.", 400);
        // Межі — до перевірки адреси: інакше після них зайняту адресу й далі було б видно за відповіддю.
        if (await LimitReachedAsync(user, DateTime.UtcNow, cancellationToken)) return TooManyRequests;
        if (!attempts.TryAskIfTaken(user.Id.Value))
            return new EmailChangeResult(null, "Забагато спроб. Спробуйте трохи пізніше.", 429);
        if (await TakenAsync(email, userId, cancellationToken))
            return new EmailChangeResult(null, "Такий email уже зайнятий.", 409);
        attempts.WasFree(user.Id.Value);

        return await IssueAsync(user, email, linkBase, notifyOld: true, cancellationToken);
    }

    public async Task<EmailChangeResult> ResendAsync(UserId userId, string linkBase,
        CancellationToken cancellationToken)
    {
        var user = await UserAsync(userId, cancellationToken);
        var pending = await LatestAsync(userId, cancellationToken);
        if (user is null || pending is null || pending.Stamp != Stamp(user))
            return new EmailChangeResult(null, "Немає запиту на зміну пошти.", 404);

        return await IssueAsync(user, pending.NewEmail, linkBase, notifyOld: false, cancellationToken);
    }

    public async Task CancelAsync(UserId userId, CancellationToken cancellationToken) =>
        await CloseOpenAsync(userId, DateTime.UtcNow, cancellationToken);

    public async Task<(bool Valid, string Language)> CheckAsync(string token, CancellationToken cancellationToken)
    {
        tenant.DisableIsolation();
        var (request, user) = await ByTokenAsync(token, cancellationToken);
        return (request is not null, user is null ? "uk" : await languages.OfAsync(user.Id, cancellationToken));
    }

    public async Task<(bool Changed, string Language)> ConfirmAsync(string token, CancellationToken cancellationToken)
    {
        // Посилання відкривають без входу: компанію визначає сам запит.
        tenant.DisableIsolation();
        var (request, user) = await ByTokenAsync(token, cancellationToken);
        var language = user is null ? "uk" : await languages.OfAsync(user.Id, cancellationToken);
        if (request is null || user is null || await TakenAsync(request.NewEmail, user.Id, cancellationToken))
            return (false, language);

        var now = DateTime.UtcNow;
        using var transaction = await context.BeginTransactionAsync(cancellationToken);
        // Одноразовість: другий паралельний запит цей запис уже не закриє.
        var claimed = await context.EmailChangeRequests
            .Where(r => r.Id == request.Id && r.ClosedAt == null)
            .ExecuteUpdateAsync(u => u.SetProperty(r => r.ClosedAt, now), cancellationToken);
        if (claimed == 0)
            return (false, language);

        user.ChangeEmail(request.NewEmail);
        try
        {
            await context.SaveChangesAsync(cancellationToken);
            transaction.Commit();
        }
        catch (Exception ex) when (UniqueViolation.Is(ex))
        {
            // Адресу тим часом зайняли.
            transaction.Rollback();
            return (false, language);
        }

        return (true, language);
    }

    private static EmailChangeResult TooManyRequests =>
        new(null, "Забагато запитів на зміну пошти. Спробуйте за годину.", 429);

    private async Task<bool> LimitReachedAsync(User user, DateTime now, CancellationToken cancellationToken) =>
        await context.EmailChangeRequests.CountAsync(
            r => r.UserId == user.Id && r.CreatedAt > now.AddHours(-1), cancellationToken) >= settings.ChangeRequestsPerHour;

    private async Task<EmailChangeResult> IssueAsync(User user, string email, string linkBase, bool notifyOld,
        CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        // Паралельні запити рахуються по черзі, інакше ліміт листів вони обійшли б.
        using var transaction = await context.BeginTransactionAsync(cancellationToken);
        await context.LockAsync($"email-change:{user.Id.Value}", cancellationToken);
        if (await LimitReachedAsync(user, now, cancellationToken)) return TooManyRequests;

        // Коли лист справді кудись іде, посилання не складаємо із заголовків запиту.
        var baseUrl = !string.IsNullOrWhiteSpace(settings.PublicBaseUrl) ? settings.PublicBaseUrl
            : settings.UsesSmtp ? null : linkBase;
        if (baseUrl is null)
        {
            logger.LogError("Email:PublicBaseUrl is not set: letters with links are not sent.");
            return new EmailChangeResult(null, "Не вдалося надіслати лист. Спробуйте пізніше.", 503);
        }

        var token = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
        var request = EmailChangeRequest.New(user.Id, email, SessionTokens.Hash(token), Stamp(user), now,
            TimeSpan.FromMinutes(settings.ChangeLinkMinutes));
        await CloseOpenAsync(user.Id, now, cancellationToken);
        context.EmailChangeRequests.Add(request);
        await context.SaveChangesAsync(cancellationToken);
        transaction.Commit();

        var language = await languages.OfAsync(user.Id, cancellationToken);
        var link = $"{baseUrl.TrimEnd('/')}/email-change/confirm?token={token}";
        var (subject, body) = EmailTexts.Confirm(language, user.FullName, link, settings.ChangeLinkMinutes);
        try
        {
            await sender.SendAsync(new EmailMessage(email, subject, body), cancellationToken);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Лист підтвердження нової пошти не надіслано.");
            request.Close(now);
            await context.SaveChangesAsync(cancellationToken);
            return new EmailChangeResult(null, "Не вдалося надіслати лист. Спробуйте пізніше.", 503);
        }

        if (notifyOld && user.Email is { } old)
        {
            var (noticeSubject, noticeBody) = EmailTexts.OldAddressNotice(language, user.FullName, email);
            try
            {
                await sender.SendAsync(new EmailMessage(old, noticeSubject, noticeBody), cancellationToken);
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                // Інформаційний лист не заступає підтвердження.
                logger.LogWarning(ex, "Повідомлення на стару пошту не надіслано.");
            }
        }

        return new EmailChangeResult(new PendingEmail(email, request.ExpiresAt));
    }

    private Task<int> CloseOpenAsync(UserId userId, DateTime now, CancellationToken cancellationToken) =>
        context.EmailChangeRequests
            .Where(r => r.UserId == userId && r.ClosedAt == null)
            .ExecuteUpdateAsync(u => u.SetProperty(r => r.ClosedAt, now), cancellationToken);

    private async Task<EmailChangeRequest?> LatestAsync(UserId userId, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        return await context.EmailChangeRequests.AsNoTracking()
            .Where(r => r.UserId == userId && r.ClosedAt == null && r.ExpiresAt > now)
            .OrderByDescending(r => r.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);
    }

    private async Task<(EmailChangeRequest?, User?)> ByTokenAsync(string token, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(token) || token.Length > 100)
            return (null, null);
        var hash = SessionTokens.Hash(token);
        var request = await context.EmailChangeRequests.AsNoTracking()
            .FirstOrDefaultAsync(r => r.TokenHash == hash, cancellationToken);
        if (request is null)
            return (null, null);
        var user = await UserAsync(request.UserId, cancellationToken);
        var valid = user is not null && request.IsPending(DateTime.UtcNow) && request.Stamp == Stamp(user);
        return (valid ? request : null, user);
    }

    private Task<User?> UserAsync(UserId userId, CancellationToken cancellationToken) =>
        context.Users.IgnoreQueryFilters()
            .FirstOrDefaultAsync(u => u.Id == userId && u.IsActive, cancellationToken);

    private Task<bool> TakenAsync(string email, UserId except, CancellationToken cancellationToken) =>
        context.UsersByEmail(email).AnyAsync(u => u.Id != except, cancellationToken);

    private static string Stamp(User user) => SessionTokens.Hash($"{user.PasswordHash}\n{user.Email}");
}
