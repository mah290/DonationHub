using System.ComponentModel.DataAnnotations;
using MailKit.Security;

namespace DonationHub.Infrastructure.Options;

public sealed class EmailOptions
{
    public const string SectionName = "Email";

    public bool Enabled { get; set; } = true;

    [Required] public string Host { get; set; } = string.Empty;
    [Range(1, 65535)] public int Port { get; set; } = 1025;
    [Required, EmailAddress] public string SenderEmail { get; set; } = string.Empty;
    [Required] public string SenderName { get; set; } = "DonationHub";

    public SecureSocketOptions Security { get; set; } = SecureSocketOptions.None;

    public string? Username { get; set; }
    public string? Password { get; set; }

    [Range(1, 120)] public int TimeoutSeconds { get; set; } = 30;
}