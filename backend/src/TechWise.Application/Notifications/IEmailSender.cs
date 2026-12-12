namespace TechWise.Application.Notifications;

/// <summary>A plain-text message handed to an <see cref="IEmailSender"/>.</summary>
public sealed record EmailMessage(string To, string Subject, string TextBody);

/// <summary>
/// Delivery boundary for transactional email. Implementations must never log or return the body,
/// because password-reset messages contain a single-use credential.
/// </summary>
public interface IEmailSender
{
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default);
}
