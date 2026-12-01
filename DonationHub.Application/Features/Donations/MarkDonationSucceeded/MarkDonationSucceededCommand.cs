using DonationHub.Application.Common.Abstractions;
using DonationHub.Application.Common.Exceptions;
using DonationHub.Application.Common.Results;
using DonationHub.Application.Features.Campaigns;
using DonationHub.Domain.Donations;
using DonationHub.Domain.Enums;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.Logging;

namespace DonationHub.Application.Features.Donations.MarkDonationSucceeded;

public sealed record MarkDonationSucceededCommand(Guid Id) : IRequest<Result<DonationDto>>;

public sealed class MarkDonationSucceededCommandValidator : AbstractValidator<MarkDonationSucceededCommand>
{
    public MarkDonationSucceededCommandValidator() => RuleFor(x => x.Id).NotEmpty();
}

internal sealed class MarkDonationSucceededCommandHandler(
    IGenericRepository<Donation> donations,
    ICampaignRepository campaigns,
    IReceiptNumberGenerator receipts,
    IUnitOfWork uow,
    TimeProvider clock,
    ILogger<MarkDonationSucceededCommandHandler> logger)
    : IRequestHandler<MarkDonationSucceededCommand, Result<DonationDto>>
{
    private const int MaxAttempts = 5;

    public async Task<Result<DonationDto>> Handle(MarkDonationSucceededCommand cmd, CancellationToken ct)
    {
        string? receipt = null;   

        for (var attempt = 1; ; attempt++)
        {
            var now = clock.GetUtcNow().UtcDateTime;

            var donation = await donations.GetByIdAsync(cmd.Id, ct);
            if (donation is null) return DonationErrors.NotFound();
            if (donation.Status != DonationStatus.Pending) return DonationErrors.InvalidState();

            var campaign = await campaigns.GetByIdIncludingDeletedAsync(donation.CampaignId, ct);
            if (campaign is null) return CampaignErrors.NotFound();

            if (campaign.Status != CampaignStatus.Active || campaign.EndDate <= now)
                logger.LogWarning(
                    "Late payment accepted for donation {DonationId}: campaign {CampaignId} is {Status} (ended {EndDate:o}).",
                    donation.Id, campaign.Id, campaign.Status, campaign.EndDate);

            receipt ??= await receipts.NextAsync(now, ct);

            donation.MarkSucceeded(campaign, receipt, now);

            try
            {
                await uow.SaveChangesAsync(ct);
                return DonationDto.From(donation, campaign.TitleEn);
            }
            catch (ConcurrencyException) when (attempt < MaxAttempts)
            {
                uow.ClearChanges();
            }
        }
    }
}