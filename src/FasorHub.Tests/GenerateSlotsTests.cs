using FasorHub.Models;
using FasorHub.Services;
using FasorHub.Tests.Support;

namespace FasorHub.Tests;

public class GenerateSlotsTests : DbTest
{
    private static long SessionsOf(long facility) => TestDb.Count("SELECT COUNT(*) FROM time_slots WHERE facility_id = {0}", facility);

    [Fact]
    public async Task GeneratesFourSessionsPerDayAllAvailable()
    {
        long facility = AddFacility();

        int created = await Schedule.GenerateSlotsAsync(facility, Today, 3);

        Assert.Equal(12, created);
        Assert.Equal(12, TestDb.Count("SELECT COUNT(*) FROM time_slots WHERE facility_id = {0} AND status = '1'", facility));
    }

    [Fact]
    public async Task RunningTwiceChangesNothing()
    {
        long facility = AddFacility();
        await Schedule.GenerateSlotsAsync(facility, Today, 5);

        int second = await Schedule.GenerateSlotsAsync(facility, Today, 5);

        Assert.Equal(0, second);
        Assert.Equal(20, SessionsOf(facility));
    }

    [Fact]
    public async Task ExistingSessionsKeepTheirStatus()
    {
        long facility = AddFacility(days: 3);
        var slots = Slots(facility, 1);
        SetSlots(slots.Take(1), SlotStatus.Occupied);
        SetSlots(slots.Skip(1).Take(1), SlotStatus.Closed);

        await Schedule.GenerateSlotsAsync(facility, Today, 3);

        Assert.Equal(SlotStatus.Occupied, SlotStatusOf(slots[0]));
        Assert.Equal(SlotStatus.Closed, SlotStatusOf(slots[1]));
    }

    [Fact]
    public async Task MissingDaysInsideTheRangeAreFilled()
    {
        long facility = AddFacility(days: 5);
        TestDb.Exec("DELETE FROM time_slots WHERE facility_id = {0} AND `date` = {1}", facility, Today.AddDays(2).ToDateTime(TimeOnly.MinValue));

        int created = await Schedule.GenerateSlotsAsync(facility, Today, 5);

        Assert.Equal(4, created);
        Assert.Equal(20, SessionsOf(facility));
    }

    [Fact]
    public async Task GenerateForAllFacilitiesStocksEveryFacilityForTheWholeHorizon()
    {
        long one = AddFacility("One");
        long two = AddFacility("Two");

        int created = await Schedule.GenerateForAllFacilitiesAsync();

        Assert.Equal(2 * ScheduleService.SlotDays * 4, created);
        Assert.Equal(ScheduleService.SlotDays * 4, SessionsOf(one));
        Assert.Equal(ScheduleService.SlotDays * 4, SessionsOf(two));
    }

    [Fact]
    public async Task GenerateForAllFacilitiesTwiceChangesNothing()
    {
        AddFacility("One");
        await Schedule.GenerateForAllFacilitiesAsync();

        Assert.Equal(0, await Schedule.GenerateForAllFacilitiesAsync());
    }

    [Fact]
    public async Task TheHorizonMovesForwardWithTheClock()
    {
        long facility = AddFacility();
        await Schedule.GenerateForAllFacilitiesAsync();
        Clock.FixAt(DateTime.UtcNow.AddDays(10));

        int created = await Schedule.GenerateForAllFacilitiesAsync();

        Assert.Equal(10 * 4, created);
    }

    [Fact]
    public async Task OverlappingRunsNeverDuplicateASession()
    {
        long facility = AddFacility();

        // Overlapping rounds of the hourly job, for example from two app instances; each locks the facility first
        var outcomes = await Race(6, _ => Schedule.GenerateForAllFacilitiesAsync());

        Assert.All(outcomes, o => Assert.Equal("ok", o));
        Assert.Equal(ScheduleService.SlotDays * 4, SessionsOf(facility));
    }

    [Fact]
    public void TheSessionHoursAreTheFourFixedRanges()
    {
        Assert.Equal(
            [("08:00", "10:00"), ("10:00", "12:00"), ("13:00", "15:00"), ("15:00", "17:00")],
            ScheduleService.Sessions.Select(s => (s.Start.ToString("HH:mm"), s.End.ToString("HH:mm"))));
    }
}
