using System.ComponentModel.DataAnnotations;
using DonationHub.Infrastructure.Options;
using FluentAssertions;

namespace DonationHub.UnitTests;

public class RateLimitOptionsTests
{
    private static List<ValidationResult> Validate(RateLimitOptions options)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(options, new ValidationContext(options), results, validateAllProperties: true);
        return results;
    }

    [Fact]
    public void Defaults_MatchTheSrs()
    {
        var options = new RateLimitOptions();

        (options.Global.PermitLimit, options.Global.WindowSeconds).Should().Be((100, 60));
        (options.Auth.PermitLimit, options.Auth.WindowSeconds).Should().Be((10, 60));
        (options.Donations.PermitLimit, options.Donations.WindowSeconds).Should().Be((20, 60));
        Validate(options).Should().BeEmpty();
    }

    [Theory]
    [InlineData(0, 60)]
    [InlineData(-5, 60)]
    [InlineData(10, 0)]
    [InlineData(10, 3601)]
    public void InvalidRule_FailsValidation(int permits, int window)
    {
        var options = new RateLimitOptions { Auth = new RateLimitRule { PermitLimit = permits, WindowSeconds = window } };

        Validate(options).Should().NotBeEmpty();
    }
}