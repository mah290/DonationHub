using DonationHub.Application.Common;
using DonationHub.Application.Common.Abstractions;
using DonationHub.Application.Common.Caching;
using DonationHub.Application.Common.Results;
using DonationHub.Application.Common.Validation;
using DonationHub.Domain.Users;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.Options;
using System.Text.Json.Serialization;

namespace DonationHub.Application.Features.Campaigns.GetSuccessStories;

public sealed record GetSuccessStoriesQuery : IRequest<Result<PagedList<CampaignListItemDto>>>
{
    [JsonIgnore] public string Language { get; init; } = Languages.English;
    public string? Search { get; init; }
    public Guid? CategoryId { get; init; }
    public CampaignSortBy SortBy { get; init; } = CampaignSortBy.CreatedAt;
    public SortDirection Direction { get; init; } = SortDirection.Desc;
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = Paging.DefaultPageSize;
}

public sealed class GetSuccessStoriesQueryValidator : AbstractValidator<GetSuccessStoriesQuery>
{
    public GetSuccessStoriesQueryValidator()
    {
        RuleFor(x => x.Language).Must(Languages.IsSupported).WithMessage("Language must be 'en' or 'ar'.");
        RuleFor(x => x.Search).MaximumLength(100);
        RuleFor(x => x.SortBy).IsInEnum();
        RuleFor(x => x.Direction).IsInEnum();
        RuleFor(x => x.Page).ValidPage();
        RuleFor(x => x.PageSize).ValidPageSize();
    }
}

internal sealed class GetSuccessStoriesQueryHandler(
    IReadDbContext read, IAsyncQueryExecutor query, TimeProvider clock,
    ICacheService cache, IOptions<CacheOptions> options)
    : IRequestHandler<GetSuccessStoriesQuery, Result<PagedList<CampaignListItemDto>>>
{
    public Task<Result<PagedList<CampaignListItemDto>>> Handle(GetSuccessStoriesQuery q, CancellationToken ct)
    {
        var key = CacheKeys.SuccessStories(
            q.Language, q.Page, q.PageSize, q.CategoryId, q.Search, q.SortBy, q.Direction);

        return cache.GetOrCreateResultAsync(CacheKeys.CampaignsGroup, key, options.Value.SuccessStoriesPolicy(),
            async token => Result<PagedList<CampaignListItemDto>>.Success(
                await CampaignListing.RunPublicAsync(
                    read, query, CampaignSpecifications.Completed(), q.Search, q.CategoryId,
                    q.SortBy, q.Direction, q.Language, q.Page, q.PageSize,
                    clock.GetUtcNow().UtcDateTime, token)), ct);
    }
}