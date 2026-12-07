
using FluentValidation;

namespace DonationHub.Application.Common.Validation;

public static class PasswordRules
{
    public static IRuleBuilderOptions<T, string> MeetsPasswordPolicy<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty()
            .MinimumLength(8)
            .Matches(@"\p{Lu}").WithErrorCode("Password.Uppercase").WithMessage("Password must contain an uppercase letter.")
            .Matches(@"\p{Ll}").WithErrorCode("Password.Lowercase").WithMessage("Password must contain a lowercase letter.")
            .Matches("[0-9]").WithErrorCode("Password.Digit").WithMessage("Password must contain a digit.");
}