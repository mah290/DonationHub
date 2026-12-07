using DonationHub.Domain.Users;
using FluentValidation;

namespace DonationHub.Application.Common.Validation;

public static class LanguageRules
{
    public static IRuleBuilderOptions<T, string> MustBeSupportedLanguage<T>(this IRuleBuilder<T, string> rule) =>
        rule.Must(Languages.IsSupported)
            .WithErrorCode("Language.Unsupported")          
            .WithMessage("Language must be 'en' or 'ar'."); 
}