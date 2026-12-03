using DonationHub.Application.Common;
using DonationHub.Application.Common.Abstractions;
using DonationHub.Application.Common.Results;
using DonationHub.Application.Common.Specifications;
using DonationHub.Domain.Campaigns;
using DonationHub.Domain.Users;

namespace DonationHub.Application.Features.Campaigns;

public enum CampaignSortBy { CreatedAt, EndDate, RaisedAmount }

internal static class CampaignListing
{
    public static IOrderedQueryable<Campaign> Sort(
        IQueryable<Campaign> query, CampaignSortBy sortBy, SortDirection direction)
    {
        var desc = direction == SortDirection.Desc;

        var ordered = sortBy switch
        {
            CampaignSortBy.EndDate => desc
                ? query.OrderByDescending(c => c.EndDate) : query.OrderBy(c => c.EndDate),
            CampaignSortBy.RaisedAmount => desc
                ? query.OrderByDescending(c => c.RaisedAmount) : query.OrderBy(c => c.RaisedAmount),
            _ => desc
                ? query.OrderByDescending(c => c.CreatedAt) : query.OrderBy(c => c.CreatedAt)
        };

        return ordered.ThenBy(c => c.Id);   
    }

    public static async Task<PagedList<CampaignListItemDto>> RunPublicAsync(
        IReadDbContext read, IAsyncQueryExecutor query, Specification<Campaign> spec,
        string? search, Guid? categoryId, CampaignSortBy sortBy, SortDirection direction,
        string language, int page, int pageSize, DateTime now, CancellationToken ct)
    {
        var arabic = language == Languages.Arabic;

        if (!string.IsNullOrWhiteSpace(search))
            spec = spec.And(CampaignSpecifications.TitleContains(search.Trim(), arabic));
        if (categoryId is { } category)
            spec = spec.And(CampaignSpecifications.InCategory(category));

        var rows = Sort(read.Campaigns.Satisfying(spec), sortBy, direction)
            .Select(CampaignReadModel.Projection(arabic));

        var paged = await rows.ToPagedListAsync(query, page, pageSize, ct);
        return paged.Map(r => CampaignReadModel.ToListItem(r, now));
    }
}