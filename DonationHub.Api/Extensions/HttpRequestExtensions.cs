using System.Globalization;
using DonationHub.Domain.Users;

namespace DonationHub.Api.Extensions;

internal static class HttpRequestExtensions
{
    public static string GetLanguage(this HttpRequest request) =>
        CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == Languages.Arabic
            ? Languages.Arabic
            : Languages.English;
}