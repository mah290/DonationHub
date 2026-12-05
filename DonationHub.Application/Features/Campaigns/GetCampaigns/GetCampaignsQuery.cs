using DonationHub.Application.Common;
using DonationHub.Application.Common.Abstractions;
using DonationHub.Application.Common.Caching;
using DonationHub.Application.Common.Results;
using DonationHub.Application.Common.Validation;
using DonationHub.Domain.Enums;
using DonationHub.Domain.Users;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.Options;
using System.Text.Json.Serialization;

namespace DonationHub.Application.Features.Campaigns.GetCampaigns;

public sealed record GetCampaignsQuery : IRequest<Result<PagedList<CampaignListItemDto>>>
{
    [JsonIgnore] public string Language { get; init; } = Languages.English;
    public string? Search { get; init; }
    public Guid? CategoryId { get; init; }
    public CampaignStatus? Status { get; init; }
    public CampaignSortBy SortBy { get; init; } = CampaignSortBy.CreatedAt;
    public SortDirection Direction { get; init; } = SortDirection.Desc;
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = Paging.DefaultPageSize;
}

public sealed class GetCampaignsQueryValidator : AbstractValidator<GetCampaignsQuery>
{
    public GetCampaignsQueryValidator()
    {
        RuleFor(x => x.Language).Must(Languages.IsSupported).WithMessage("Language must be 'en' or 'ar'.");
        RuleFor(x => x.Search).MaximumLength(100);
        RuleFor(x => x.Status!.Value).IsInEnum()
            .NotEqual(CampaignStatus.Cancelled).WithMessage("Cancelled campaigns are not public.")
            .When(x => x.Status is not null);
        RuleFor(x => x.SortBy).IsInEnum();         
        RuleFor(x => x.Direction).IsInEnum();
        RuleFor(x => x.Page).ValidPage();
        RuleFor(x => x.PageSize).ValidPageSize();
    }
}

//internal sealed class GetCampaignsQueryHandler(
//    IReadDbContext read, IAsyncQueryExecutor query, TimeProvider clock)
//    : IRequestHandler<GetCampaignsQuery, Result<PagedList<CampaignListItemDto>>>
//{
//    public async Task<Result<PagedList<CampaignListItemDto>>> Handle(GetCampaignsQuery q, CancellationToken ct)
//    {
//        var spec = CampaignSpecifications.WithStatus(q.Status ?? CampaignStatus.Active);

//        return await CampaignListing.RunPublicAsync(
//            read, query, spec, q.Search, q.CategoryId, q.SortBy, q.Direction,
//            q.Language, q.Page, q.PageSize, clock.GetUtcNow().UtcDateTime, ct);
//    }
//}
internal sealed class GetCampaignsQueryHandler(
    IReadDbContext read, IAsyncQueryExecutor query, TimeProvider clock,
    ICacheService cache, IOptions<CacheOptions> options)
    : IRequestHandler<GetCampaignsQuery, Result<PagedList<CampaignListItemDto>>>
{
    public Task<Result<PagedList<CampaignListItemDto>>> Handle(GetCampaignsQuery q, CancellationToken ct)
    {
        var status = q.Status ?? CampaignStatus.Active;   
        var key = CacheKeys.CampaignList(
            q.Language, q.Page, q.PageSize, q.CategoryId, status, q.Search, q.SortBy, q.Direction);

        return cache.GetOrCreateResultAsync(CacheKeys.CampaignsGroup, key, options.Value.ListPolicy(),
            async token => Result<PagedList<CampaignListItemDto>>.Success(
                await CampaignListing.RunPublicAsync(
                    read, query, CampaignSpecifications.WithStatus(status), q.Search, q.CategoryId,
                    q.SortBy, q.Direction, q.Language, q.Page, q.PageSize,
                    clock.GetUtcNow().UtcDateTime, token)), ct);
    }
}