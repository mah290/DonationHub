using DonationHub.Application.Common.Abstractions;
using DonationHub.Application.Common.Events;
using DonationHub.Domain.Campaigns;
using DonationHub.Domain.Donations;
using MediatR;

namespace DonationHub.Application.Features.Notifications;

internal sealed class EnqueueGoalEmailOnCampaignCompleted(IBackgroundJobScheduler jobs)
    : INotificationHandler<DomainEventNotification<CampaignCompletedEvent>>
{
    public Task Handle(DomainEventNotification<CampaignCompletedEvent> n, CancellationToken ct)
    {
        jobs.EnqueueCampaignGoalReachedEmail(n.DomainEvent.CampaignId);
        return Task.CompletedTask;
    }
}

internal sealed class EnqueueReceiptEmailOnDonationSucceeded(IBackgroundJobScheduler jobs)
    : INotificationHandler<DomainEventNotification<DonationSucceededEvent>>
{
    public Task Handle(DomainEventNotification<DonationSucceededEvent> n, CancellationToken ct)
    {
        jobs.EnqueueDonationReceiptEmail(n.DomainEvent.DonationId);
        return Task.CompletedTask;
    }
}