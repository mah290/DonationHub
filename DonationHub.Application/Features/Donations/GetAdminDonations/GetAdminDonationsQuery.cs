using System.Text.Json.Serialization;
using DonationHub.Application.Common;
using DonationHub.Application.Common.Abstractions;
using DonationHub.Application.Common.Results;
using DonationHub.Domain.Donations;
using DonationHub.Domain.Enums;
using DonationHub.Domain.Users;
using FluentValidation;
using MediatR;

namespace DonationHub.Application.Features.Donations.GetAdminDonations;

public sealed record GetAdminDonationsQuery : IRequest<Result<PagedResult<DonationDto>>>
{
    [JsonIgnore] public string Language { get; init; } = Languages.English;
    public DonationStatus? Status { get; init; }
    public Guid? CampaignId { get; init; }
    public Guid? DonorId { get; init; }
    public DateTime? From { get; init; }
    public DateTime? To { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;
}

public sealed class GetAdminDonationsQueryValidator : AbstractValidator<GetAdminDonationsQuery>
{
    public GetAdminDonationsQueryValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.Status!.Value).IsInEnum().When(x => x.Status is not null);
        RuleFor(x => x.To!.Value).GreaterThanOrEqualTo(x => x.From!.Value)
            .WithMessage("'To' must not be earlier than 'From'.")
            .When(x => x.From is not null && x.To is not null);
        RuleFor(x => x.Language).Must(Languages.IsSupported);
    }
}

internal sealed class GetAdminDonationsQueryHandler(IReadDbContext read, IAsyncQueryExecutor query)
    : IRequestHandler<GetAdminDonationsQuery, Result<PagedResult<DonationDto>>>
{
    public async Task<Result<PagedResult<DonationDto>>> Handle(GetAdminDonationsQuery q, CancellationToken ct)
    {
        IQueryable<Donation> filtered = read.Donations;

        if (q.Status is { } status) filtered = filtered.Where(d => d.Status == status);
        if (q.CampaignId is { } campaignId) filtered = filtered.Where(d => d.CampaignId == campaignId);
        if (q.DonorId is { } donorId) filtered = filtered.Where(d => d.DonorUserId == donorId);
        if (q.From is { } from)
        {
            var fromUtc = from.ToUtc();
            filtered = filtered.Where(d => d.CreatedAt >= fromUtc);
        }
        if (q.To is { } to)
        {
            var toExclusive = to.TimeOfDay == TimeSpan.Zero ? to.Date.AddDays(1) : to;
            var toUtc = toExclusive.ToUtc();
            filtered = filtered.Where(d => d.CreatedAt < toUtc);
        }

        var total = await query.CountAsync(filtered, ct);
        var items = await query.ToListAsync(
            DonationReadModel.Project(filtered, read.CampaignsIncludingDeleted, q.Language == Languages.Arabic)
                .Skip((q.Page - 1) * q.PageSize)
                .Take(q.PageSize), ct);

        return new PagedResult<DonationDto>(items, q.Page, q.PageSize, total);
    }
}