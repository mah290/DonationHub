using DonationHub.Application.Common.Abstractions;
using DonationHub.Application.Common.Caching;
using DonationHub.Application.Common.Results;
using DonationHub.Application.Common.Validation;
using DonationHub.Domain.Users;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.Options;

namespace DonationHub.Application.Features.Campaigns.GetCampaignById;

public sealed record GetCampaignByIdQuery(Guid Id, string Language) : IRequest<Result<CampaignDetailsDto>>;

public sealed class GetCampaignByIdQueryValidator : AbstractValidator<GetCampaignByIdQuery>
{
    public GetCampaignByIdQueryValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Language).MustBeSupportedLanguage();
    }
}

internal sealed class GetCampaignByIdQueryHandler(
    IReadDbContext read, IAsyncQueryExecutor query, TimeProvider clock,
    ICacheService cache, IOptions<CacheOptions> options)
    : IRequestHandler<GetCampaignByIdQuery, Result<CampaignDetailsDto>>
{
    public Task<Result<CampaignDetailsDto>> Handle(GetCampaignByIdQuery q, CancellationToken ct) =>
        cache.GetOrCreateResultAsync(
            CacheKeys.CampaignGroup(q.Id), CacheKeys.CampaignDetails(q.Language), options.Value.DetailsPolicy(),
            async token =>
            {
                var row = await query.FirstOrDefaultAsync(
                    read.Campaigns
                        .Where(c => c.Id == q.Id)
                        .Select(CampaignReadModel.Projection(q.Language == Languages.Arabic)), token);

                if (row is null) return Result<CampaignDetailsDto>.Failure(CampaignErrors.NotFound());

                return Result<CampaignDetailsDto>.Success(
                    CampaignReadModel.ToDetails(row, clock.GetUtcNow().UtcDateTime));
            }, ct);
}