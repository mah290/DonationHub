using System.Security.Cryptography;
using System.Text;
using DonationHub.Infrastructure.Options;
using Microsoft.Extensions.Options;

namespace DonationHub.Api.Hangfire;

internal sealed class DashboardBasicAuthMiddleware(
    RequestDelegate next, IOptions<HangfireDashboardOptions> options, ILogger<DashboardBasicAuthMiddleware> logger)
{
    private const string DashboardPath = "/hangfire";

    public async Task InvokeAsync(HttpContext http)
    {
        if (!http.Request.Path.StartsWithSegments(DashboardPath))
        {
            await next(http);
            return;
        }

        if (IsAuthorized(http.Request.Headers.Authorization.ToString()))
        {
            await next(http);
            return;
        }

        logger.LogWarning("Unauthorized Hangfire dashboard access attempt from {Ip}.",
            http.Connection.RemoteIpAddress);

        http.Response.StatusCode = StatusCodes.Status401Unauthorized;
        http.Response.Headers.WWWAuthenticate = "Basic realm=\"DonationHub Hangfire\", charset=\"UTF-8\"";
    }

    private bool IsAuthorized(string header)
    {
        if (!header.StartsWith("Basic ", StringComparison.OrdinalIgnoreCase))
            return false;

        string decoded;
        try
        {
            decoded = Encoding.UTF8.GetString(Convert.FromBase64String(header["Basic ".Length..].Trim()));
        }
        catch (FormatException)
        {
            return false;
        }

        var separator = decoded.IndexOf(':');
        if (separator < 0) return false;

        var expected = options.Value;

        var userOk = FixedTimeEquals(decoded[..separator], expected.UserName);
        var passOk = FixedTimeEquals(decoded[(separator + 1)..], expected.Password);

        return userOk & passOk;   
    }

    private static bool FixedTimeEquals(string actual, string expected) =>
        CryptographicOperations.FixedTimeEquals(
            SHA256.HashData(Encoding.UTF8.GetBytes(actual)),
            SHA256.HashData(Encoding.UTF8.GetBytes(expected)));
}