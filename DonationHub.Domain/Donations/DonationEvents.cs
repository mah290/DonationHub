using DonationHub.Domain.Common;

namespace DonationHub.Domain.Donations;

public sealed record DonationSucceededEvent(Guid DonationId, Guid CampaignId, DateTime OccurredAtUtc) : IDomainEvent;