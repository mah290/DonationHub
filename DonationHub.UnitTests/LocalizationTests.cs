using System.Globalization;
using DonationHub.Application.Common.Abstractions;
using DonationHub.Application.Common.Behaviors;
using DonationHub.Application.Common.Caching;
using DonationHub.Application.Common.Results;
using DonationHub.Application.Features.Auth;
using DonationHub.Application.Features.Auth.Register;
using DonationHub.Application.Features.Categories.GetCategories;
using DonationHub.Application.Resources;
using DonationHub.Domain.Categories;
using FluentAssertions;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;

namespace DonationHub.UnitTests;

internal static class TestLocalizer
{
    // الـ resx الحقيقية، مش mock
    public static IStringLocalizer<SharedResource> Create() =>
        new StringLocalizer<SharedResource>(new ResourceManagerStringLocalizerFactory(
            Options.Create(new LocalizationOptions()), NullLoggerFactory.Instance));
}

internal sealed class CultureScope : IDisposable
{
    private readonly CultureInfo _previous = CultureInfo.CurrentUICulture;

    public CultureScope(string culture) => CultureInfo.CurrentUICulture = new CultureInfo(culture);

    public void Dispose() => CultureInfo.CurrentUICulture = _previous;
}

public class ResourceCompletenessTests
{
    private static readonly string[] ErrorCodes =
    [
        "Validation.Failed", "Auth.InvalidCredentials", "Auth.EmailAlreadyExists", "Auth.RefreshTokenInvalid",
        "Auth.AccountDeactivated", "Auth.CurrentPasswordIncorrect", "Auth.UnsupportedLanguage",
        "Auth.Unauthorized", "Auth.Forbidden", "Category.NotFound", "Category.HasCampaigns",
        "Category.NameAlreadyExists", "Campaign.NotFound", "Campaign.NotActive", "Campaign.GoalBelowRaised",
        "Campaign.EndDateInPast", "Campaign.ConcurrencyConflict", "Donation.NotFound",
        "Donation.AmountOutOfRange", "Donation.InvalidState", "Common.RateLimited", "Common.InternalError",
        "Common.BadRequest", "File.InvalidType", "File.TooLarge", "Payment.InvalidSignature",
        "Idempotency.KeyReusedWithDifferentRequest"
    ];

    private static readonly string[] ValidationKeys = new[]
    {
        "NotEmptyValidator", "EmailValidator", "MaximumLengthValidator", "MinimumLengthValidator",
        "GreaterThanValidator", "GreaterThanOrEqualValidator", "InclusiveBetweenValidator", "EnumValidator",
        "NotEqualValidator", "ScalePrecisionValidator", "PredicateValidator", "Password.Uppercase",
        "Password.Lowercase", "Password.Digit", "Language.Unsupported", "Role.Invalid",
        "Campaign.StatusNotPublic", "DateRange.Invalid"
    }.Select(k => $"Validation.{k}").ToArray();

    //private static readonly string[] ValidationKeys =
    //[
    //    "NotEmptyValidator", "EmailValidator", "MaximumLengthValidator", "MinimumLengthValidator",
    //    "GreaterThanValidator", "GreaterThanOrEqualValidator", "InclusiveBetweenValidator", "EnumValidator",
    //    "NotEqualValidator", "ScalePrecisionValidator", "PredicateValidator", "Password.Uppercase",
    //    "Password.Lowercase", "Password.Digit", "Language.Unsupported", "Role.Invalid",
    //    "Campaign.StatusNotPublic", "DateRange.Invalid"
    //].Select(k => $"Validation.{k}").ToArray();

    public static IEnumerable<object[]> AllKeys =>
        ErrorCodes.Concat(ValidationKeys).Select(k => new object[] { k });

    [Theory]
    [MemberData(nameof(AllKeys))]
    public void EveryKey_ExistsInEnglish_AndHasADifferentArabicTranslation(string key)
    {
        var localizer = TestLocalizer.Create();

        string english, arabic;
        using (new CultureScope("en")) { var s = localizer[key]; s.ResourceNotFound.Should().BeFalse(); english = s.Value; }
        using (new CultureScope("ar")) { var s = localizer[key]; s.ResourceNotFound.Should().BeFalse(); arabic = s.Value; }

        arabic.Should().NotBe(english);
    }

    [Fact]
    public void AmountOutOfRange_FillsTheArguments_InBothLanguages()
    {
        var localizer = TestLocalizer.Create();

        using (new CultureScope("en"))
            localizer["Donation.AmountOutOfRange", "1", "10000"].Value.Should().Contain("1").And.Contain("10000");
        using (new CultureScope("ar"))
            localizer["Donation.AmountOutOfRange", "1", "10000"].Value.Should().Contain("10000").And.Contain("بين");
    }
}

public class ValidationLocalizationTests
{
    private static ValidationBehavior<RegisterCommand, Result<UserProfileDto>> Behavior() =>
        new([new RegisterCommandValidator()], TestLocalizer.Create());

    private static async Task<IReadOnlyDictionary<string, string[]>> Validate()
    {
        var result = await Behavior().Handle(
            new RegisterCommand { Email = "bad", FullName = "", Password = "Passw0rd1", PreferredLanguage = "fr" },
            _ => Task.FromResult(Result<UserProfileDto>.Success(null!)), CancellationToken.None);

        return result.Error.ValidationErrors!;
    }

    [Fact]
    public async Task English_Messages()
    {
        using var _ = new CultureScope("en");

        var errors = await Validate();

        errors["email"][0].Should().Contain("not a valid email");
        errors["fullName"][0].Should().Contain("Full name").And.Contain("must not be empty");
        errors["preferredLanguage"][0].Should().Be("Language must be 'en' or 'ar'.");
    }

    [Fact]
    public async Task Arabic_Messages_UseLocalizedFieldNames()
    {
        using var _ = new CultureScope("ar");

        var errors = await Validate();

        errors["email"][0].Should().Contain("بريداً إلكترونياً");
        errors["fullName"][0].Should().Contain("الاسم الكامل");     // مش "Full name"
        errors["preferredLanguage"][0].Should().Contain("'en' أو 'ar'");
    }

    [Fact]
    public async Task Keys_StayCamelCase_InEveryLanguage()
    {
        using var _ = new CultureScope("ar");

        (await Validate()).Keys.Should().BeEquivalentTo("email", "fullName", "preferredLanguage");
    }
}

public class GetCategoriesLocalizationTests
{
    private readonly Mock<IReadDbContext> _read = new();
    private readonly ICacheService _cache = NoCache.Instance;

    public GetCategoriesLocalizationTests()
    {
        var now = TestData.Start.UtcDateTime;
        _read.Setup(r => r.Categories).Returns(new List<Category>
        {
            Category.Create("صحة", "Health", "رعاية طبية", "Medical care", now)
        }.AsQueryable());
    }

    private async Task<DonationHub.Application.Features.Categories.CategoryPublicDto> First(string language) =>
        (await new GetCategoriesQueryHandler(_read.Object, new InMemoryQueryExecutor(), _cache,
            Options.Create(new CacheOptions())).Handle(new GetCategoriesQuery(language), CancellationToken.None))
        .Value[0];

    [Fact]
    public async Task English_ReturnsEnglishNameAndDescription()
    {
        var category = await First("en");

        (category.Name, category.Description).Should().Be(("Health", "Medical care"));
    }

    [Fact]
    public async Task Arabic_ReturnsArabicNameAndDescription()
    {
        var category = await First("ar");

        (category.Name, category.Description).Should().Be(("صحة", "رعاية طبية"));
    }

    [Fact]
    public void CacheKeys_DifferByLanguage() =>
        CacheKeys.CategoriesList("en").Should().NotBe(CacheKeys.CategoriesList("ar"));
}