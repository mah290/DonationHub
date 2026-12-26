using Hangfire.Dashboard;

namespace DonationHub.Api.Hangfire;

internal sealed class DashboardAuthorizationFilter : IDashboardAuthorizationFilter
{
    public bool Authorize(DashboardContext context)
    {
        var http = context.GetHttpContext();
        var header = http.Request.Headers.Authorization.ToString();

        return header.StartsWith("Basic ", StringComparison.OrdinalIgnoreCase);
    }
}