using FasorHub.Data;
using FasorHub.Infrastructure;
using FasorHub.Models;
using FasorHub.Services;
using FasorHub.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace FasorHub.Tests;

// The hourly job runs its first round when the app starts; each of its two jobs fails on its own
public class ScheduledJobsTests : DbTest
{
    private static ServiceProvider Provider(Action<IServiceCollection>? change = null)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<AppDbContext>(o => o.UseMySql(TestDb.ConnectionString, FasorHub.Data.Db.ServerVersion));
        services.AddScoped<ScheduleService>();
        services.AddScoped<BookingReviewService>();
        change?.Invoke(services);
        return services.BuildServiceProvider();
    }

    // Starts the job, waits for the condition, and stops it again
    private static async Task RunUntil(ServiceProvider provider, Func<bool> done)
    {
        var job = new ScheduledJobs(provider.GetRequiredService<IServiceScopeFactory>(), NullLogger<ScheduledJobs>.Instance);
        await job.StartAsync(CancellationToken.None);
        try
        {
            for (int i = 0; i < 100 && !done(); i++)
            {
                await Task.Delay(200);
            }
        }
        finally
        {
            await job.StopAsync(CancellationToken.None);
        }
        Assert.True(done(), "The first round did not finish in time");
    }

    private long OverdueBooking()
    {
        long facility = AddFacility(days: 5, startOffset: -4);
        return AddBooking(AddUser(), Slots(facility, -2).Take(1));
    }

    [Fact]
    public async Task TheFirstRoundHandlesOverdueBookingsAndCreatesSessions()
    {
        long booking = OverdueBooking();
        long empty = AddFacility("Empty court");
        using var provider = Provider();

        await RunUntil(provider, () =>
            StatusOf(booking) == BookingStatus.Rejected
            && TestDb.Count("SELECT COUNT(*) FROM time_slots WHERE facility_id = {0}", empty) == ScheduleService.SlotDays * 4);

        Assert.Equal(Messages.Get("p26"), BookingOf(booking).RejectionReason);
    }

    [Fact]
    public async Task AFailingOverdueJobStillLetsTheSessionsBeCreated()
    {
        long empty = AddFacility("Empty court");
        using var provider = Provider(s => s.AddScoped<BookingReviewService>(_ => throw new InvalidOperationException("overdue job failed")));

        await RunUntil(provider, () => TestDb.Count("SELECT COUNT(*) FROM time_slots WHERE facility_id = {0}", empty) == ScheduleService.SlotDays * 4);
    }

    [Fact]
    public async Task AFailingSessionJobStillLetsOverdueBookingsBeHandled()
    {
        long booking = OverdueBooking();
        using var provider = Provider(s => s.AddScoped<ScheduleService>(_ => throw new InvalidOperationException("session job failed")));

        await RunUntil(provider, () => StatusOf(booking) == BookingStatus.Rejected);
    }

    [Fact]
    public async Task TheJobStopsCleanlyWhenTheAppShutsDown()
    {
        using var provider = Provider();
        var job = new ScheduledJobs(provider.GetRequiredService<IServiceScopeFactory>(), NullLogger<ScheduledJobs>.Instance);

        await job.StartAsync(CancellationToken.None);
        var stopping = job.StopAsync(CancellationToken.None);

        Assert.Equal(stopping, await Task.WhenAny(stopping, Task.Delay(TimeSpan.FromSeconds(30))));
    }
}
