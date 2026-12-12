using DonationHub.Application.Common.Abstractions;
using DonationHub.Application.Common.Caching;
using DonationHub.Application.Common.Results;
using DonationHub.Application.Features.Campaigns;
using DonationHub.Domain.Enums;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.Options;

namespace DonationHub.Application.Features.Donations.GetRecentDonors;

public sealed record RecentDonorDto(string? DonorName, bool IsAnonymous, decimal Amount, DateTime DonatedAt);

public sealed record GetRecentDonorsQuery(Guid CampaignId, int Limit = 10)
    : IRequest<Result<IReadOnlyList<RecentDonorDto>>>;

public sealed class GetRecentDonorsQueryValidator : AbstractValidator<GetRecentDonorsQuery>
{
    public GetRecentDonorsQueryValidator()
    {
        RuleFor(x => x.CampaignId).NotEmpty();
        RuleFor(x => x.Limit).InclusiveBetween(1, Paging.MaxPageSize);
    }
}

internal sealed class GetRecentDonorsQueryHandler(
    IReadDbContext read, IAsyncQueryExecutor query, ICacheService cache, IOptions<CacheOptions> options)
    : IRequestHandler<GetRecentDonorsQuery, Result<IReadOnlyList<RecentDonorDto>>>
{
    public Task<Result<IReadOnlyList<RecentDonorDto>>> Handle(GetRecentDonorsQuery q, CancellationToken ct) =>
        cache.GetOrCreateResultAsync(
            CacheKeys.CampaignGroup(q.CampaignId), $"recent-donors:{q.Limit}", options.Value.DetailsPolicy(),
            async token =>
            {
                if (await query.CountAsync(read.Campaigns.Where(c => c.Id == q.CampaignId), token) == 0)
                    return Result<IReadOnlyList<RecentDonorDto>>.Failure(CampaignErrors.NotFound());

                var rows = from d in read.Donations
                           join u in read.DonorNames on d.DonorUserId equals u.Id
                           where d.CampaignId == q.CampaignId && d.Status == DonationStatus.Succeeded
                           orderby d.CompletedAt descending, d.Id
                           select new RecentDonorDto(
                               d.IsAnonymous ? null : u.FullName,    
                               d.IsAnonymous, d.Amount, d.CompletedAt ?? d.CreatedAt);

                IReadOnlyList<RecentDonorDto> items = await query.ToListAsync(rows.Take(q.Limit), token);
                return Result<IReadOnlyList<RecentDonorDto>>.Success(items);
            }, ct);
}