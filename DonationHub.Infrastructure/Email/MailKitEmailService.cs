using DonationHub.Application.Common.Abstractions;
using DonationHub.Infrastructure.Options;
using MailKit;
using MailKit.Net.Smtp;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;

namespace DonationHub.Infrastructure.Email;

internal sealed class MailKitEmailService(IOptions<EmailOptions> options, ILogger<MailKitEmailService> logger)
    : IEmailService
{
    public async Task SendAsync(EmailMessage message, CancellationToken ct = default)
    {
        var settings = options.Value;

        if (!settings.Enabled)
        {
            logger.LogWarning("Email sending is disabled; skipped '{Subject}'.", message.Subject);
            return;
        }

        var mime = Build(settings, message);

        using var client = new SmtpClient { Timeout = settings.TimeoutSeconds * 1000 };

        await client.ConnectAsync(settings.Host, settings.Port, settings.Security, ct);

        if (!string.IsNullOrEmpty(settings.Username))
            await client.AuthenticateAsync(settings.Username, settings.Password ?? string.Empty, ct);

        await client.SendAsync(mime, ct);
        await client.DisconnectAsync(quit: true, ct);
    }

    internal static MimeMessage Build(EmailOptions settings, EmailMessage message)
    {
        var mime = new MimeMessage();
        mime.From.Add(new MailboxAddress(settings.SenderName, settings.SenderEmail));
        mime.To.Add(new MailboxAddress(message.ToName, message.ToEmail));
        mime.Subject = message.Subject;

        var body = new BodyBuilder { HtmlBody = message.HtmlBody };

        foreach (var attachment in message.Attachments ?? [])
            body.Attachments.Add(attachment.FileName, attachment.Content, ContentType.Parse(attachment.ContentType));

        mime.Body = body.ToMessageBody();
        return mime;
    }
}