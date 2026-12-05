using DonationHub.Application.Common;
using DonationHub.Application.Features.Campaigns;
using DonationHub.Domain.Enums;

namespace DonationHub.Application.Common.Caching;

public static class CacheKeys
{
    // Groups: وحدة الـ invalidation
    public const string CategoriesGroup = "categories";
    public const string CampaignsGroup = "campaigns";                       // القوائم والـ success stories
    public static string CampaignGroup(Guid id) => $"campaign:{id:N}";      // تفاصيل حملة واحدة

    // الـ Categories بترجع اللغتين، فمفيش لغة في الـ key
    public const string CategoriesList = "list";

    public static string CampaignList(
        string language, int page, int pageSize, Guid? categoryId, CampaignStatus status,
        string? search, CampaignSortBy sortBy, SortDirection direction) =>
        $"list:{language}:page={page}:size={pageSize}:cat={Id(categoryId)}:status={status}" +
        $":search={Normalize(search)}:sort={sortBy}-{direction}";

    public static string SuccessStories(
        string language, int page, int pageSize, Guid? categoryId,
        string? search, CampaignSortBy sortBy, SortDirection direction) =>
        $"stories:{language}:page={page}:size={pageSize}:cat={Id(categoryId)}" +
        $":search={Normalize(search)}:sort={sortBy}-{direction}";

    public static string CampaignDetails(string language) => $"details:{language}";

    private static string Id(Guid? id) => id?.ToString("N") ?? "-";

    // "Water " و"water" نفس النتيجة، فنفس الـ key
    private static string Normalize(string? search) =>
        string.IsNullOrWhiteSpace(search) ? "-" : search.Trim().ToLowerInvariant();
}