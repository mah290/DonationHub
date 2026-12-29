using DonationHub.Application.Common.Abstractions;
using DonationHub.Domain.Campaigns;
using DonationHub.Domain.Donations;
using Microsoft.Extensions.Logging;

namespace DonationHub.Application.Features.Notifications.Jobs;

public sealed class NotificationJobs(
    IReadDbContext read,
    IAsyncQueryExecutor query,
    IEmailService email,
    IEmailTemplates templates,
    ILogger<NotificationJobs> logger)
{
    public async Task SendDonationReceiptAsync(Guid donationId, CancellationToken ct)
    {
        var row = await query.FirstOrDefaultAsync(
            from d in read.Donations
            join c in read.CampaignsIncludingDeleted on d.CampaignId equals c.Id
            join u in read.UserContacts on d.DonorUserId equals u.Id
            where d.Id == donationId && d.Status == Domain.Enums.DonationStatus.Succeeded
            select new
            {
                u.Email,
                u.FullName,
                u.PreferredLanguage,
                CampaignTitle = u.PreferredLanguage == "ar" ? c.TitleAr : c.TitleEn,
                d.Amount,
                d.ReceiptNumber,
                PaidAt = d.CompletedAt ?? d.CreatedAt,
                d.ReceiptFileName
            }, ct);

        if (row is null || row.ReceiptNumber is null)
        {
            logger.LogWarning("Receipt email skipped: donation {DonationId} not found or not succeeded.", donationId);
            return;
        }

        var mail = templates.Receipt(row.PreferredLanguage, new ReceiptEmailModel(
            row.FullName, row.CampaignTitle, row.Amount, row.ReceiptNumber, row.PaidAt));

        await email.SendAsync(new EmailMessage(row.Email, row.FullName, mail.Subject, mail.HtmlBody), ct);

        logger.LogInformation("Receipt email sent for donation {DonationId}.", donationId);
    }

    public async Task SendCampaignGoalReachedAsync(Guid campaignId, CancellationToken ct)
    {
        var row = await query.FirstOrDefaultAsync(
            from c in read.CampaignsIncludingDeleted
            join u in read.UserContacts on c.CreatedByUserId equals u.Id
            where c.Id == campaignId && c.Status == Domain.Enums.CampaignStatus.Completed
            select new
            {
                u.Email,
                u.FullName,
                u.PreferredLanguage,
                CampaignTitle = u.PreferredLanguage == "ar" ? c.TitleAr : c.TitleEn,
                c.GoalAmount,
                c.RaisedAmount
            }, ct);

        if (row is null)
        {
            logger.LogWarning("Goal email skipped: campaign {CampaignId} not found or not completed.", campaignId);
            return;
        }

        var mail = templates.CampaignGoalReached(row.PreferredLanguage, new CampaignGoalEmailModel(
            row.FullName, row.CampaignTitle, row.GoalAmount, row.RaisedAmount));

        await email.SendAsync(new EmailMessage(row.Email, row.FullName, mail.Subject, mail.HtmlBody), ct);

        logger.LogInformation("Goal-reached email sent for campaign {CampaignId}.", campaignId);
    }
}