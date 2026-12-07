using DonationHub.Application.Common.Results;
using DonationHub.Application.Features.Campaigns;
using DonationHub.Application.Features.Donations;
using DonationHub.Domain.Common;

namespace DonationHub.Application.Common.Behaviors;

internal static class DomainErrorMap
{
    // Maps domain exception codes to application error results.
    public static Error? Map(DomainException ex) => ex.Code switch
    {
        "Campaign.EndDateInPast" => CampaignErrors.EndDateInPast(),
        "Campaign.GoalBelowRaised" => CampaignErrors.GoalBelowRaised(),
        "Campaign.NotActive" => CampaignErrors.NotActive(),
        //"Donation.AmountOutOfRange" => DonationErrors.AmountOutOfRange(ex.Message),
        "Donation.AmountOutOfRange" => DonationErrors.AmountOutOfRange(ex.Message, ex.Args),
        "Donation.InvalidState" => DonationErrors.InvalidState(),
        "Campaign.InvalidGoal" => CommonErrors.ValidationFailed(
            new Dictionary<string, string[]> { ["goalAmount"] = [ex.Message] }),
        _ => null
    };
}