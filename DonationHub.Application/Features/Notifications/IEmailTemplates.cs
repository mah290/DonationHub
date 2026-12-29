namespace DonationHub.Application.Features.Notifications;

public sealed record RenderedEmail(string Subject, string HtmlBody);

public sealed record ReceiptEmailModel(
    string DonorName, string CampaignTitle, decimal Amount, string ReceiptNumber, DateTime PaidAtUtc);

public sealed record CampaignGoalEmailModel(
    string CreatorName, string CampaignTitle, decimal GoalAmount, decimal RaisedAmount);

public interface IEmailTemplates
{
    RenderedEmail Receipt(string language, ReceiptEmailModel model);
    RenderedEmail CampaignGoalReached(string language, CampaignGoalEmailModel model);
}