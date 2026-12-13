namespace Application.Common.Email;

public record EmailMessage(string To, string Subject, string Body);

public interface IEmailSender
{
    /// <summary>Кидає виняток, якщо лист не вдалося передати.</summary>
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken);
}
