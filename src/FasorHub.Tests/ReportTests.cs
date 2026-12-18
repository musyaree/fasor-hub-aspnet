using FasorHub.Models;
using FasorHub.Tests.Support;

namespace FasorHub.Tests;

public class ReportTests : DbTest
{
    private readonly long alice;
    private readonly long court;

    public ReportTests()
    {
        alice = AddUser("alice@example.test", name: "Alice");
        court = AddFacility(days: 10);
    }

    private DateOnly Day(int offset) => Today.AddDays(offset);

    [Fact]
    public async Task TheStatusTotalsCountEveryBookingOfThePeriod()
    {
        AddBooking(alice, Slots(court, 1).Take(1), BookingStatus.Approved);
        AddBooking(alice, Slots(court, 2).Take(1), BookingStatus.Approved);
        AddBooking(alice, Slots(court, 3).Take(1), BookingStatus.Rejected);
        AddBooking(alice, Slots(court, 4).Take(1), BookingStatus.PendingCancellation, BookingStatus.Approved);

        var report = await Report.GenerateAsync(Day(0), Day(9), null);

        Assert.Equal(4, report.Details.Count);
        Assert.Equal(
            [(BookingStatus.Approved, 2), (BookingStatus.Rejected, 1), (BookingStatus.PendingCancellation, 1)],
            report.StatusCounts.Select(s => (s.Status, s.Count)));
    }

    [Fact]
    public async Task OnlyApprovedBookingsCountAsFacilityBookings()
    {
        AddBooking(alice, Slots(court, 1).Take(1), BookingStatus.Approved);
        AddBooking(alice, Slots(court, 2).Take(1), BookingStatus.PendingCancellation, BookingStatus.Approved);
        AddBooking(alice, Slots(court, 3).Take(1), BookingStatus.PendingVerification);
        SetSlots(Slots(court, 1).Take(1), SlotStatus.Occupied);

        var usage = (await Report.GenerateAsync(Day(0), Day(9), null)).FacilityUsage.Single();

        Assert.Equal(1, usage.BookingCount);
        Assert.Equal(1, usage.OccupiedSessions);
    }

    [Fact]
    public async Task UsageIsOccupiedSessionsOverBookableSessions()
    {
        long id = AddBooking(alice, Slots(court, 1), BookingStatus.Approved);
        SetSlots(Slots(court, 1), SlotStatus.Occupied);

        var usage = (await Report.GenerateAsync(Day(1), Day(1), null)).FacilityUsage.Single();

        Assert.Equal(4, usage.OccupiedSessions);
        Assert.Equal(4, usage.BookableSessions);
        Assert.Equal(100, usage.UsagePercent);
        Assert.True(id > 0);
    }

    [Fact]
    public async Task ClosedSessionsAreLeftOutOfTheDenominator()
    {
        AddBooking(alice, Slots(court, 1).Take(1), BookingStatus.Approved);
        SetSlots(Slots(court, 1).Take(1), SlotStatus.Occupied);
        SetSlots(Slots(court, 1).Skip(2), SlotStatus.Closed);

        var usage = (await Report.GenerateAsync(Day(1), Day(1), null)).FacilityUsage.Single();

        Assert.Equal(2, usage.BookableSessions);
        Assert.Equal(50, usage.UsagePercent);
    }

    [Fact]
    public async Task AFacilityWithNoBookableSessionsHasZeroUsage()
    {
        SetSlots(Slots(court, 1), SlotStatus.Closed);
        AddBooking(alice, Slots(court, 1).Take(1), BookingStatus.Rejected);

        var usage = (await Report.GenerateAsync(Day(1), Day(1), null)).FacilityUsage.Single();

        Assert.Equal(0, usage.BookableSessions);
        Assert.Equal(0, usage.UsagePercent);
    }

    [Fact]
    public async Task BookingsOutsideThePeriodAreLeftOut()
    {
        AddBooking(alice, Slots(court, 1).Take(1));
        long inside = AddBooking(alice, Slots(court, 5).Take(1));
        AddBooking(alice, Slots(court, 9).Take(1));

        var report = await Report.GenerateAsync(Day(3), Day(6), null);

        Assert.Equal([inside], report.Details.Select(d => d.Booking.Id));
    }

    [Fact]
    public async Task ThePeriodIncludesItsFirstAndLastDay()
    {
        long first = AddBooking(alice, Slots(court, 2).Take(1));
        long last = AddBooking(alice, Slots(court, 4).Take(1));

        var report = await Report.GenerateAsync(Day(2), Day(4), null);

        Assert.Equal([first, last], report.Details.Select(d => d.Booking.Id).Order());
    }

    [Fact]
    public async Task ThePeriodCanBeNarrowedToOneFacility()
    {
        long other = AddFacility("Court B1", "Tennis", days: 10);
        long mine = AddBooking(alice, Slots(court, 1).Take(1));
        AddBooking(alice, Slots(other, 1).Take(1));

        var report = await Report.GenerateAsync(Day(0), Day(9), court);

        Assert.Equal([mine], report.Details.Select(d => d.Booking.Id));
        Assert.Equal(["Court A1"], report.FacilityUsage.Select(f => f.FacilityName));
    }

    [Fact]
    public async Task AllFacilitiesAreListedInUsageEvenWithoutBookings()
    {
        AddFacility("Court B1", "Tennis", days: 10);
        AddBooking(alice, Slots(court, 1).Take(1));

        var report = await Report.GenerateAsync(Day(0), Day(9), null);

        Assert.Equal(["Court A1", "Court B1"], report.FacilityUsage.Select(f => f.FacilityName));
    }

    [Fact]
    public async Task AnEmptyPeriodHasNoDetails()
    {
        var report = await Report.GenerateAsync(Day(0), Day(9), null);

        Assert.Empty(report.Details);
        Assert.Empty(report.StatusCounts);
    }

    [Fact]
    public async Task EachDetailNamesTheApplicantFacilityAndNumberOfSessions()
    {
        AddBooking(alice, Slots(court, 2).Take(3));

        var detail = (await Report.GenerateAsync(Day(0), Day(9), null)).Details.Single();

        Assert.Equal("Alice", detail.RequesterName);
        Assert.Equal("Court A1", detail.FacilityName);
        Assert.Equal(Day(2), detail.BookingDate);
        Assert.Equal(3, detail.SessionCount);
    }

    [Fact]
    public async Task TheFacilityListIsAlphabetical()
    {
        AddFacility("Alpha");

        Assert.Equal(["Alpha", "Court A1"], (await Report.FacilitiesAsync()).Select(f => f.Name));
    }
}
