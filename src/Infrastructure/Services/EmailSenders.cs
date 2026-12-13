using System.Net;
using System.Net.Mail;
using System.Text;
using Application.Common.Email;
using Application.Common.Settings;
using Microsoft.Extensions.Logging;

namespace Infrastructure.Services;

/// <summary>Для розробки: лист у журналі й файлом у теці, назовні нічого не йде.</summary>
public class LogEmailSender(EmailSettings settings, ILogger<LogEmailSender> logger) : IEmailSender
{
    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        var text = $"To: {message.To}\nSubject: {message.Subject}\n\n{message.Body}\n";
        logger.LogInformation("Лист (не надсилається, Email:Provider=log):\n{Letter}", text);
        var directory = Directory.CreateDirectory(settings.OutboxDirectory);
        await File.WriteAllTextAsync(
            Path.Combine(directory.FullName, $"{DateTime.UtcNow:yyyyMMdd-HHmmss-fff}-{Guid.NewGuid():N}.txt"),
            text, Encoding.UTF8, cancellationToken);
    }
}

/// <summary>
/// SMTP зі STARTTLS (Gmail: порт 587 і пароль застосунку). Вбудованого
/// <see cref="SmtpClient"/> для цього досить, окремий пакет не потрібен.
/// </summary>
public class SmtpEmailSender(EmailSettings settings) : IEmailSender
{
    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        var from = string.IsNullOrWhiteSpace(settings.From) ? settings.User : settings.From;
        if (string.IsNullOrWhiteSpace(from))
            throw new InvalidOperationException("Email:From or Email:User is not set.");

        using var client = new SmtpClient(settings.Host, settings.Port) { EnableSsl = settings.EnableSsl };
        // Google показує пароль застосунку четвірками з пробілами.
        if (!string.IsNullOrWhiteSpace(settings.User))
            client.Credentials = new NetworkCredential(settings.User, settings.Password?.Replace(" ", ""));

        using var mail = new MailMessage(from, message.To, message.Subject, message.Body)
        {
            SubjectEncoding = Encoding.UTF8,
            BodyEncoding = Encoding.UTF8
        };
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));
        await client.SendMailAsync(mail, timeout.Token);
    }
}
