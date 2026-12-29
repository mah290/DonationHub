using System.Globalization;
using System.Net;
using DonationHub.Domain.Users;

namespace DonationHub.Application.Features.Notifications;

internal sealed class EmailTemplates : IEmailTemplates
{
    public RenderedEmail Receipt(string language, ReceiptEmailModel m)
    {
        var ar = language == Languages.Arabic;
        var amount = Money(m.Amount, ar);
        var date = m.PaidAtUtc.ToString("yyyy-MM-dd HH:mm 'UTC'", CultureInfo.InvariantCulture);

        return ar
            ? new($"إيصال تبرعك رقم {m.ReceiptNumber}",
                Layout(true, "شكراً لتبرعك",
                    $"<p>عزيزنا {E(m.DonorName)}،</p>" +
                    $"<p>شكراً لك على تبرعك بمبلغ <strong>{amount}</strong> لحملة «{E(m.CampaignTitle)}».</p>" +
                    $"<p>رقم الإيصال: <strong>{E(m.ReceiptNumber)}</strong><br/>التاريخ: {date}</p>" +
                    "<p>تجد إيصالك مرفقاً بهذه الرسالة بصيغة PDF.</p>"))
            : new($"Your donation receipt {m.ReceiptNumber}",
                Layout(false, "Thank you for your donation",
                    $"<p>Dear {E(m.DonorName)},</p>" +
                    $"<p>Thank you for donating <strong>{amount}</strong> to the campaign “{E(m.CampaignTitle)}”.</p>" +
                    $"<p>Receipt number: <strong>{E(m.ReceiptNumber)}</strong><br/>Date: {date}</p>" +
                    "<p>Your receipt is attached to this email as a PDF.</p>"));
    }

    public RenderedEmail CampaignGoalReached(string language, CampaignGoalEmailModel m)
    {
        var ar = language == Languages.Arabic;
        var goal = Money(m.GoalAmount, ar);
        var raised = Money(m.RaisedAmount, ar);

        return ar
            ? new($"تهانينا! حملتك «{m.CampaignTitle}» حققت هدفها",
                Layout(true, "حملتك حققت هدفها 🎉",
                    $"<p>عزيزنا {E(m.CreatorName)}،</p>" +
                    $"<p>تهانينا! وصلت حملة «{E(m.CampaignTitle)}» إلى هدفها.</p>" +
                    $"<p>المبلغ المستهدف: <strong>{goal}</strong><br/>المبلغ المجموع: <strong>{raised}</strong></p>" +
                    "<p>شكراً لك على جهدك، والشكر لكل المتبرعين.</p>"))
            : new($"Congratulations! Your campaign “{m.CampaignTitle}” reached its goal",
                Layout(false, "Your campaign reached its goal 🎉",
                    $"<p>Dear {E(m.CreatorName)},</p>" +
                    $"<p>Congratulations! The campaign “{E(m.CampaignTitle)}” has reached its goal.</p>" +
                    $"<p>Goal: <strong>{goal}</strong><br/>Raised: <strong>{raised}</strong></p>" +
                    "<p>Thank you for your work, and thanks to every donor.</p>"));
    }

    private static string E(string value) => WebUtility.HtmlEncode(value);

    private static string Money(decimal value, bool arabic) =>
        arabic ? $"{value.ToString("N2", CultureInfo.InvariantCulture)} USD"
               : $"USD {value.ToString("N2", CultureInfo.InvariantCulture)}";

    private static string Layout(bool arabic, string title, string content)
    {
        var (dir, lang, align, font) = arabic
            ? ("rtl", "ar", "right", "Tahoma, Arial")
            : ("ltr", "en", "left", "Segoe UI, Arial");

        return $"""
            <!DOCTYPE html>
            <html dir="{dir}" lang="{lang}">
            <head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"><title>{title}</title></head>
            <body style="margin:0;padding:24px;background:#f4f6f8;font-family:{font},sans-serif;">
              <div dir="{dir}" style="max-width:560px;margin:0 auto;background:#ffffff;border-radius:8px;padding:24px;text-align:{align};color:#222;line-height:1.7;">
                <h2 style="margin-top:0;color:#0f766e;">{title}</h2>
                {content}
                <hr style="border:none;border-top:1px solid #e5e7eb;margin:24px 0;"/>
                <p style="font-size:12px;color:#6b7280;">DonationHub</p>
              </div>
            </body>
            </html>
            """;
    }
}