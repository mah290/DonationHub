using Hangfire.Common;
using Hangfire.Server;
using Hangfire.States;
using Hangfire.Storage;
using DonationHub.Infrastructure.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DonationHub.Infrastructure.Jobs;

internal sealed class ErrorLoggingRetryFilter(
    IOptions<HangfireDashboardOptions> options, ILogger<ErrorLoggingRetryFilter> logger)
    : JobFilterAttribute, IElectStateFilter, IApplyStateFilter
{
    private static readonly int[] DelaysSeconds = [10, 60, 300];

    public void OnStateElection(ElectStateContext context)
    {
        if (context.CandidateState is not FailedState failed)
            return;

        var retryCount = context.GetJobParameter<int>("RetryCount");
        var maxAttempts = options.Value.RetryAttempts;

        logger.LogError(failed.Exception,
            "Background job {JobId} ({Job}) failed on attempt {Attempt} of {Total}.",
            context.BackgroundJob.Id, context.BackgroundJob.Job,
            retryCount + 1, maxAttempts + 1);

        if (retryCount >= maxAttempts)
        {
            logger.LogError(
                "Background job {JobId} ({Job}) exhausted all {Attempts} retries and will stay Failed.",
                context.BackgroundJob.Id, context.BackgroundJob.Job, maxAttempts);
            return;
        }

        var delay = TimeSpan.FromSeconds(DelaysSeconds[Math.Min(retryCount, DelaysSeconds.Length - 1)]);

        context.SetJobParameter("RetryCount", retryCount + 1);
        context.CandidateState = new ScheduledState(delay)
        {
            Reason = $"Retry {retryCount + 1} of {maxAttempts}: {failed.Exception.GetType().Name}"
        };
    }

    public void OnStateApplied(ApplyStateContext context, IWriteOnlyTransaction transaction) { }

    public void OnStateUnapplied(ApplyStateContext context, IWriteOnlyTransaction transaction) { }
}