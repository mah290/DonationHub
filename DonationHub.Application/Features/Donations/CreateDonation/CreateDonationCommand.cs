using DonationHub.Application.Common.Abstractions;
using DonationHub.Application.Common.Results;
using DonationHub.Application.Features.Campaigns;
using DonationHub.Domain.Donations;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.Options;
using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json.Serialization;

namespace DonationHub.Application.Features.Donations.CreateDonation
{
    public sealed record CreateDonationCommand : IRequest<Result<DonationDto>>
    {
        [JsonIgnore]public Guid CampaignId { get; init; }
        [JsonIgnore]public Guid UserId { get; init; }
        public decimal Amount { get; init; }
        public bool IsAnonymous { get; init; }
    }

    public sealed class CreateDonationCommandValidator : AbstractValidator<CreateDonationCommand>
    {
        public CreateDonationCommandValidator()
        {
            RuleFor(x => x.CampaignId).NotEmpty();
            RuleFor(x => x.UserId).NotEmpty();

        }
    }

    internal sealed class CreateDonationCommandHandler(
    ICampaignRepository campaigns,
    IGenericRepository<Donation> donations,
    IOptions<DonationOptions> options,
    IUnitOfWork uow,
    TimeProvider clock) : IRequestHandler<CreateDonationCommand, Result<DonationDto>>
    {
        public async Task<Result<DonationDto>> Handle(CreateDonationCommand cmd, CancellationToken ct)
        {
            var now = clock.GetUtcNow().UtcDateTime;

            var campaign = await campaigns.GetByIdAsync(cmd.CampaignId, ct);
            if (campaign is null) return CampaignErrors.NotFound();

            var donation = Donation.Create(campaign, cmd.UserId, cmd.Amount, options.Value, now , cmd.IsAnonymous);

            await donations.AddAsync(donation, ct);
            await uow.SaveChangesAsync(ct);

            return DonationDto.From(donation, campaign.TitleEn);
        }
    }
}
