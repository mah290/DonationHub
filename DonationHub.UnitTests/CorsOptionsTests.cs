using System.ComponentModel.DataAnnotations;
using DonationHub.Infrastructure.Options;
using FluentAssertions;

namespace DonationHub.UnitTests;

public class CorsOptionsTests
{
    private static List<ValidationResult> Validate(CorsOptions options)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(options, new ValidationContext(options), results, validateAllProperties: true);
        return results;
    }

    private static CorsOptions With(params string[] origins) => new() { AllowedOrigins = origins };

    [Fact]
    public void ExactOrigins_AreValid()
        => Validate(With("https://app.donationhub.example", "http://localhost:3000")).Should().BeEmpty();

    [Fact]
    public void NoOrigins_FailsOnStartup()
        => Validate(new CorsOptions()).Should().NotBeEmpty();

    [Theory]
    [InlineData("*")]
    [InlineData("https://*.example.com")]
    public void Wildcards_AreRejected(string origin)
        => Validate(With(origin)).Should().NotBeEmpty();

    [Theory]
    [InlineData("https://app.example.com/")]      
    [InlineData("https://app.example.com/path")]
    [InlineData("app.example.com")]
    [InlineData("ftp://app.example.com")]
    public void MalformedOrigins_AreRejected(string origin)
        => Validate(With(origin)).Should().NotBeEmpty();

    [Fact]
    public void WildcardMethodsOrHeaders_AreRejected()
    {
        var options = With("https://app.example.com");
        options.AllowedMethods = ["*"];
        Validate(options).Should().NotBeEmpty();

        options = With("https://app.example.com");
        options.AllowedHeaders = ["*"];
        Validate(options).Should().NotBeEmpty();
    }

    [Fact]
    public void Credentials_AreOffByDefault_AndNeverWithoutExactOrigins()
    {
        var options = With("https://app.example.com");
        options.AllowCredentials.Should().BeFalse();

        var risky = With("*");
        risky.AllowCredentials = true;
        Validate(risky).Should().NotBeEmpty();      
    }
}