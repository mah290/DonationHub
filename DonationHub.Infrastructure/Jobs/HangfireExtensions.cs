using DonationHub.Infrastructure.Options;
using DonationHub.Infrastructure.Persistence;
using Hangfire;
using Hangfire.Common;
using Hangfire.SqlServer;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace DonationHub.Infrastructure.Jobs;

public static class HangfireExtensions
{
    public static IServiceCollection AddBackgroundJobs(this IServiceCollection services)
    {
        services.AddSingleton<ErrorLoggingRetryFilter>();

        services.AddHangfire((sp, config) =>
        {
            var db = sp.GetRequiredService<IOptions<DatabaseOptions>>().Value;

            //GlobalJobFilters.Filters.Remove(
            //    GlobalJobFilters.Filters.OfType<AutomaticRetryAttribute>().SingleOrDefault()?.Instance
            //    ?? new object());
            var defaultRetryFilter = GlobalJobFilters.Filters
            .OfType<JobFilter>()
            .SingleOrDefault(f => f.Instance is AutomaticRetryAttribute);

            if (defaultRetryFilter?.Instance is not null)
            {
                GlobalJobFilters.Filters.Remove(defaultRetryFilter.Instance);
            }


            config
                .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
                .UseSimpleAssemblyNameTypeSerializer()
                .UseRecommendedSerializerSettings()
                .UseSqlServerStorage(db.ConnectionString, new SqlServerStorageOptions
                {
                    SchemaName = "HangFire",
                    PrepareSchemaIfNecessary = true,                
                    QueuePollInterval = TimeSpan.Zero,               
                    UseRecommendedIsolationLevel = true,
                    DisableGlobalLocks = true,
                    CommandBatchMaxTimeout = TimeSpan.FromMinutes(5),
                    SlidingInvisibilityTimeout = TimeSpan.FromMinutes(5)
                })
                .UseFilter(sp.GetRequiredService<ErrorLoggingRetryFilter>());
        });

        services.AddHangfireServer((sp, server) =>
        {
            server.WorkerCount = sp.GetRequiredService<IOptions<HangfireDashboardOptions>>().Value.WorkerCount;
            server.ServerName = $"donationhub-{Environment.MachineName}";
        });

        return services;

    }
}