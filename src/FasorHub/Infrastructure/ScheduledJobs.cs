using FasorHub.Services;

namespace FasorHub.Infrastructure;

// Every hour: handle overdue bookings, then generate sessions. The first round runs when the app starts.
public class ScheduledJobs(IServiceScopeFactory scopes, ILogger<ScheduledJobs> log) : BackgroundService
{
    private static readonly TimeSpan Every = TimeSpan.FromHours(1);

    private readonly IServiceScopeFactory scopes = scopes;
    private readonly ILogger<ScheduledJobs> log = log;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Every);
        try
        {
            do
            {
                await RunRoundAsync();
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException)
        {
            // The app is shutting down
        }
    }

    // One round: overdue bookings first, then sessions, so a failing job never blocks the other.
    // Each job gets its own scope, so a failure leaves no half saved state behind for the next one.
    private async Task RunRoundAsync()
    {
        try
        {
            using var scope = scopes.CreateScope();
            int handled = await scope.ServiceProvider.GetRequiredService<BookingReviewService>().ExpireAllOverdueAsync();
            log.LogInformation("Overdue bookings handled: {Count}", handled);
        }
        catch (Exception e)
        {
            log.LogWarning(e, "Scheduled job failed");
        }

        try
        {
            using var scope = scopes.CreateScope();
            int created = await scope.ServiceProvider.GetRequiredService<ScheduleService>().GenerateForAllFacilitiesAsync();
            log.LogInformation("Sessions created: {Count}", created);
        }
        catch (Exception e)
        {
            log.LogWarning(e, "Session generation failed");
        }
    }
}
