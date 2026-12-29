namespace DonationHub.Application.Common.Abstractions;

public sealed record EmailAttachment(string FileName, byte[] Content, string ContentType = "application/pdf");

public sealed record EmailMessage(
    string ToEmail,
    string ToName,
    string Subject,
    string HtmlBody,
    IReadOnlyList<EmailAttachment>? Attachments = null);

public interface IEmailService
{
    Task SendAsync(EmailMessage message, CancellationToken ct = default);
}