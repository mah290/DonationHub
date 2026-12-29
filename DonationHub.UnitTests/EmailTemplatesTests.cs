using DonationHub.Application.Common.Abstractions;
using DonationHub.Application.Features.Notifications;
using DonationHub.Application.Features.Notifications.Jobs;
using DonationHub.Domain.Campaigns;
using DonationHub.Domain.Donations;
using DonationHub.Infrastructure.Email;
using DonationHub.Infrastructure.Options;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace DonationHub.UnitTests;

public class EmailTemplatesTests
{
    private readonly EmailTemplates _sut = new();
    private static readonly DateTime Paid = new(2026, 12, 29, 10, 30, 0, DateTimeKind.Utc);

    private static ReceiptEmailModel Receipt(string name = "Ali", string title = "Water Well") =>
        new(name, title, 25m, "DN-2026-000042", Paid);

    [Fact]
    public void Arabic_IsRightToLeft_AndLocalized()
    {
        var mail = _sut.Receipt("ar", Receipt());

        mail.HtmlBody.Should().Contain("<html dir=\"rtl\" lang=\"ar\">")
            .And.Contain("text-align:right").And.Contain("شكراً لتبرعك");
        mail.Subject.Should().Contain("إيصال").And.Contain("DN-2026-000042");
    }

    [Fact]
    public void English_IsLeftToRight()
    {
        var mail = _sut.Receipt("en", Receipt());

        mail.HtmlBody.Should().Contain("<html dir=\"ltr\" lang=\"en\">").And.Contain("Thank you for your donation");
        mail.Subject.Should().Be("Your donation receipt DN-2026-000042");
    }

    [Fact]
    public void UnknownLanguage_FallsBackToEnglish()
        => _sut.Receipt("fr", Receipt()).HtmlBody.Should().Contain("lang=\"en\"");

    [Fact]
    public void UserSuppliedValues_AreHtmlEncoded()
    {
        var mail = _sut.Receipt("en", Receipt(name: "<script>alert(1)</script>", title: "A & B"));

        mail.HtmlBody.Should().NotContain("<script>").And.Contain("&lt;script&gt;").And.Contain("A &amp; B");
    }

    [Fact]
    public void GoalReached_BothLanguages()
    {
        var model = new CampaignGoalEmailModel("Sara", "School", 1000m, 1000m);

        _sut.CampaignGoalReached("en", model).Subject.Should().Contain("reached its goal");
        var ar = _sut.CampaignGoalReached("ar", model);
        ar.HtmlBody.Should().Contain("dir=\"rtl\"").And.Contain("School");
        ar.Subject.Should().Contain("حققت هدفها");
    }
}

public class MailKitEmailServiceTests
{
    private static readonly EmailOptions Settings = new()
    { Host = "localhost", Port = 1025, SenderEmail = "no-reply@donationhub.local", SenderName = "DonationHub" };

    [Fact]
    public void Build_SetsAddressesSubjectAndHtml()
    {
        var mime = MailKitEmailService.Build(Settings,
            new EmailMessage("ali@test.com", "Ali", "Hello", "<p>Hi</p>"));

        mime.From.Mailboxes.Single().Address.Should().Be("no-reply@donationhub.local");
        mime.To.Mailboxes.Single().Address.Should().Be("ali@test.com");
        mime.Subject.Should().Be("Hello");
        mime.HtmlBody.Should().Be("<p>Hi</p>");
    }

    [Fact]
    public void Build_AddsAttachments()
    {
        var mime = MailKitEmailService.Build(Settings, new EmailMessage(
            "ali@test.com", "Ali", "Receipt", "<p>x</p>",
            [new EmailAttachment("receipt.pdf", [1, 2, 3])]));

        var attachment = mime.Attachments.Single();
        attachment.ContentType.MimeType.Should().Be("application/pdf");
        ((MimeKit.MimePart)attachment).FileName.Should().Be("receipt.pdf");
    }

    [Fact]
    public async Task Disabled_SendsNothingAndDoesNotConnect()
    {
        var sut = new MailKitEmailService(
            Microsoft.Extensions.Options.Options.Create(new EmailOptions
            { Enabled = false, Host = "unreachable.invalid", SenderEmail = "a@b.c" }),
            NullLogger<MailKitEmailService>.Instance);

        var act = () => sut.SendAsync(new EmailMessage("a@b.c", "A", "s", "b"));

        await act.Should().NotThrowAsync();   // لو حاول يتصل كان هيرمي
    }

    [Fact]
    public async Task UnreachableServer_Throws_SoHangfireCanRetry()
    {
        var sut = new MailKitEmailService(
            Microsoft.Extensions.Options.Options.Create(new EmailOptions
            { Host = "127.0.0.1", Port = 1, SenderEmail = "a@b.c", TimeoutSeconds = 2 }),
            NullLogger<MailKitEmailService>.Instance);

        var act = () => sut.SendAsync(new EmailMessage("a@b.c", "A", "s", "b"));

        await act.Should().ThrowAsync<Exception>();   // مبنبلعش الخطأ
    }
}

public class NotificationJobsTests
{
    private readonly DateTime _now = TestData.Start.UtcDateTime;
    private readonly Mock<IReadDbContext> _read = new();
    private readonly Mock<IEmailService> _email = new();
    private readonly List<Donation> _donations = [];
    private readonly List<UserContactRow> _users = [];
    private readonly Campaign _campaign;
    private readonly Guid _donor = Guid.NewGuid();

    public NotificationJobsTests()
    {
        _campaign = TestData.NewCampaign(_now, goal: 100m);
        _read.Setup(r => r.Donations).Returns(() => _donations.AsQueryable());
        _read.Setup(r => r.CampaignsIncludingDeleted).Returns(() => new List<Campaign> { _campaign }.AsQueryable());
        _read.Setup(r => r.UserContacts).Returns(() => _users.AsQueryable());
    }

    private NotificationJobs Jobs() => new(_read.Object, new InMemoryQueryExecutor(), _email.Object,
        new EmailTemplates(), NullLogger<NotificationJobs>.Instance);

    private Donation SucceededDonation(string language)
    {
        _users.Add(new UserContactRow(_donor, "ali@test.com", "Ali", language));
        var donation = Donation.Create(_campaign, _donor, 40m, new DonationOptions(), _now);
        donation.MarkSucceeded(_campaign, "DN-2026-000001", _now);
        _donations.Add(donation);
        return donation;
    }

    [Theory]
    [InlineData("ar", "dir=\"rtl\"")]
    [InlineData("en", "dir=\"ltr\"")]
    public async Task Receipt_IsSentInTheRecipientsLanguage(string language, string expected)
    {
        var donation = SucceededDonation(language);
        EmailMessage? sent = null;
        _email.Setup(e => e.SendAsync(It.IsAny<EmailMessage>(), It.IsAny<CancellationToken>()))
            .Callback<EmailMessage, CancellationToken>((m, _) => sent = m).Returns(Task.CompletedTask);

        await Jobs().SendDonationReceiptAsync(donation.Id, CancellationToken.None);

        sent!.ToEmail.Should().Be("ali@test.com");
        sent.HtmlBody.Should().Contain(expected).And.Contain("DN-2026-000001");
    }

    [Fact]
    public async Task Receipt_ForPendingDonation_SendsNothing()
    {
        _users.Add(new UserContactRow(_donor, "ali@test.com", "Ali", "en"));
        var pending = Donation.Create(_campaign, _donor, 40m, new DonationOptions(), _now);
        _donations.Add(pending);

        await Jobs().SendDonationReceiptAsync(pending.Id, CancellationToken.None);

        _email.Verify(e => e.SendAsync(It.IsAny<EmailMessage>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task SendFailure_PropagatesSoTheJobIsRetried()
    {
        var donation = SucceededDonation("en");
        _email.Setup(e => e.SendAsync(It.IsAny<EmailMessage>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("smtp down"));

        var act = () => Jobs().SendDonationReceiptAsync(donation.Id, CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task GoalReached_EmailsTheCampaignCreator()
    {
        _users.Add(new UserContactRow(_campaign.CreatedByUserId, "owner@test.com", "Owner", "ar"));
        var donation = Donation.Create(_campaign, _donor, 100m, new DonationOptions(), _now);
        donation.MarkSucceeded(_campaign, "DN-2026-000002", _now);   // الحملة بقت Completed
        EmailMessage? sent = null;
        _email.Setup(e => e.SendAsync(It.IsAny<EmailMessage>(), It.IsAny<CancellationToken>()))
            .Callback<EmailMessage, CancellationToken>((m, _) => sent = m).Returns(Task.CompletedTask);

        await Jobs().SendCampaignGoalReachedAsync(_campaign.Id, CancellationToken.None);

        sent!.ToEmail.Should().Be("owner@test.com");
        sent.HtmlBody.Should().Contain("dir=\"rtl\"");
    }

    [Fact]
    public void DonationSucceeded_RaisesAnEvent()
    {
        var donation = SucceededDonation("en");

        donation.DomainEvents.OfType<DonationSucceededEvent>().Should().ContainSingle()
            .Which.DonationId.Should().Be(donation.Id);
    }
}