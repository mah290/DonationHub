namespace DonationHub.Application.Common.Abstractions;

public interface IBackgroundJobScheduler
{
    void EnqueueDonationReceiptEmail(Guid donationId);
    void EnqueueCampaignGoalReachedEmail(Guid campaignId);
}