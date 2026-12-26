using System.ComponentModel.DataAnnotations;
using System.Text;
using DonationHub.Api.Hangfire;
using DonationHub.Infrastructure.Options;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace DonationHub.UnitTests;

public class HangfireDashboardOptionsTests
{
    private static List<ValidationResult> Validate(HangfireDashboardOptions o)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(o, new ValidationContext(o), results, validateAllProperties: true);
        return results;
    }

    private static HangfireDashboardOptions Valid() =>
        new() { UserName = "admin-user", Password = "a-strong-password-1" };

    [Fact]
    public void ValidOptions_Pass() => Validate(Valid()).Should().BeEmpty();

    [Fact]
    public void MissingPassword_FailsOnStartup()
    {
        var options = Valid();
        options.Password = "";

        Validate(options).Should().NotBeEmpty();
    }

    [Fact]
    public void ShortPassword_IsRejected()
    {
        var options = Valid();
        options.Password = "short";

        Validate(options).Should().NotBeEmpty();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(11)]
    public void RetryAttempts_OutsideRange_IsRejected(int attempts)
    {
        var options = Valid();
        options.RetryAttempts = attempts;

        Validate(options).Should().NotBeEmpty();
    }

    [Fact]
    public void Defaults_HaveAtLeastThreeRetries()
        => new HangfireDashboardOptions().RetryAttempts.Should().BeGreaterThanOrEqualTo(3);
}

public class DashboardBasicAuthMiddlewareTests
{
    private const string User = "hangfire-admin";
    private const string Pass = "a-strong-password-1";

    private static async Task<(int Status, bool NextCalled, string? Challenge)> Call(string path, string? authorization)
    {
        var nextCalled = false;
        var middleware = new DashboardBasicAuthMiddleware(
            _ => { nextCalled = true; return Task.CompletedTask; },
            Options.Create(new HangfireDashboardOptions { UserName = User, Password = Pass }),
            NullLogger<DashboardBasicAuthMiddleware>.Instance);

        var http = new DefaultHttpContext();
        http.Request.Path = path;
        if (authorization is not null) http.Request.Headers.Authorization = authorization;

        await middleware.InvokeAsync(http);

        return (http.Response.StatusCode, nextCalled, http.Response.Headers.WWWAuthenticate.ToString());
    }

    private static string Basic(string user, string pass) =>
        "Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes($"{user}:{pass}"));

    [Fact]
    public async Task NoCredentials_Gets401WithBasicChallenge()
    {
        var (status, next, challenge) = await Call("/hangfire", null);

        status.Should().Be(401);
        next.Should().BeFalse();
        challenge.Should().StartWith("Basic");
    }

    [Theory]
    [InlineData("wrong-user", Pass)]
    [InlineData(User, "wrong-password")]
    [InlineData("", "")]
    public async Task WrongCredentials_AreRejected(string user, string pass)
    {
        var (status, next, _) = await Call("/hangfire/jobs/failed", Basic(user, pass));

        status.Should().Be(401);
        next.Should().BeFalse();
    }

    [Fact]
    public async Task MalformedHeader_IsRejected_NotThrown()
    {
        (await Call("/hangfire", "Basic !!!not-base64!!!")).Status.Should().Be(401);
        (await Call("/hangfire", "Bearer some.jwt.token")).Status.Should().Be(401);
    }

    [Fact]
    public async Task CorrectCredentials_PassThrough()
    {
        var (_, next, _) = await Call("/hangfire/jobs/enqueued", Basic(User, Pass));

        next.Should().BeTrue();
    }

    [Fact]
    public async Task OtherPaths_AreNotChallenged()
    {
        var (status, next, _) = await Call("/api/v1/campaigns", null);

        next.Should().BeTrue();
        status.Should().Be(200);
    }
}