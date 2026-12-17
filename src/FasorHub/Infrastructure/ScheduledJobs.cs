using FasorHub.Services;

namespace FasorHub.Infrastructure;

// Every hour: handle overdue bookings, then generate sessions. Issue #13 fills in the loop.
public class ScheduledJobs(IServiceScopeFactory scopes, ILogger<ScheduledJobs> log) : BackgroundService
{
    private readonly IServiceScopeFactory scopes = scopes;
    private readonly ILogger<ScheduledJobs> log = log;

    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Issue #13: run a round now and then every hour with a PeriodicTimer, in a new scope each round:
        // BookingReviewService.ExpireAllOverdueAsync, then ScheduleService.GenerateForAllFacilitiesAsync.
        // A failing round is logged and the next hour tries again.
        return Task.CompletedTask;
    }
}
