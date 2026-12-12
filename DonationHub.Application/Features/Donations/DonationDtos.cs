using DonationHub.Domain.Campaigns;
using DonationHub.Domain.Donations;
using DonationHub.Domain.Enums;

namespace DonationHub.Application.Features.Donations;

public sealed record DonationDto(
    Guid Id,
    Guid CampaignId,
    string CampaignTitle,
    Guid DonorUserId,
    decimal Amount,
    DonationStatus Status,
    DateTime CreatedAt,
    DateTime? CompletedAt,
    string? FailureReason,
    string? ReceiptNumber, bool IsAnonymous)
{
    public static DonationDto From(Donation d, string campaignTitle) => new(
    d.Id, d.CampaignId, campaignTitle, d.DonorUserId, d.Amount, d.Status,
    d.CreatedAt, d.CompletedAt, d.FailureReason, d.ReceiptNumber, d.IsAnonymous);
}

internal static class DonationReadModel
{
    public static IQueryable<DonationDto> Project(
        IQueryable<Donation> donations, IQueryable<Campaign> campaigns, bool arabic) =>
        from d in donations
        join c in campaigns on d.CampaignId equals c.Id
        orderby d.CreatedAt descending, d.Id
        select new DonationDto(
            d.Id, d.CampaignId, arabic ? c.TitleAr : c.TitleEn, d.DonorUserId, d.Amount, d.Status,
            d.CreatedAt, d.CompletedAt, d.FailureReason, d.ReceiptNumber, d.IsAnonymous);
}