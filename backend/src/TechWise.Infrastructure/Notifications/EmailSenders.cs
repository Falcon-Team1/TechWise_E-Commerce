using System.Text;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TechWise.Application.Notifications;

namespace TechWise.Infrastructure.Notifications;

/// <summary>
/// Development-only sender. Writes each message as a <c>.eml</c> file into a local outbox directory
/// and logs only the recipient, subject, and file path — never the body, which may contain a
/// single-use reset token.
/// </summary>
public sealed class DevelopmentEmailSender(
    IOptions<EmailOptions> options,
    ILogger<DevelopmentEmailSender> logger) : IEmailSender
{
    private readonly EmailOptions _options = options.Value;

    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);

        var directory = string.IsNullOrWhiteSpace(_options.DevOutboxPath)
            ? Path.Combine(Path.GetTempPath(), "techwise-dev-outbox")
            : _options.DevOutboxPath;

        Directory.CreateDirectory(directory);

        var fileName = $"{DateTimeOffset.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.eml";
        var path = Path.Combine(directory, fileName);

        var content = new StringBuilder()
            .Append("To: ").AppendLine(message.To)
            .Append("Subject: ").AppendLine(message.Subject)
            .Append("Date: ").AppendLine(DateTimeOffset.UtcNow.ToString("R"))
            .AppendLine("Content-Type: text/plain; charset=utf-8")
            .AppendLine()
            .AppendLine(message.TextBody)
            .ToString();

        await File.WriteAllTextAsync(path, content, Encoding.UTF8, cancellationToken).ConfigureAwait(false);

        logger.LogInformation(
            "Development email captured for {Recipient}: {Subject}. Local file: {Path}.",
            message.To,
            message.Subject,
            path);
    }
}

/// <summary>
/// Honest placeholder for an environment with no delivery provider configured. It records that a
/// message would have been sent and does not pretend delivery succeeded.
/// </summary>
public sealed class DisabledEmailSender(ILogger<DisabledEmailSender> logger) : IEmailSender
{
    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        _ = cancellationToken;
        logger.LogWarning(
            "Email delivery is not configured. A {Subject} message for {Recipient} was not sent.",
            message.Subject,
            message.To);

        return Task.CompletedTask;
    }
}
