using DonationHub.Application.Common.Abstractions;
using DonationHub.Application.Features.Notifications.Jobs;
using Hangfire;

namespace DonationHub.Infrastructure.Jobs;

internal sealed class HangfireJobScheduler(IBackgroundJobClient client) : IBackgroundJobScheduler
{
    public void EnqueueDonationReceiptEmail(Guid donationId) =>
        client.Enqueue<NotificationJobs>(j => j.SendDonationReceiptAsync(donationId, CancellationToken.None));

    public void EnqueueCampaignGoalReachedEmail(Guid campaignId) =>
        client.Enqueue<NotificationJobs>(j => j.SendCampaignGoalReachedAsync(campaignId, CancellationToken.None));
}