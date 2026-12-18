using FasorHub.Models;
using FasorHub.Tests.Support;

namespace FasorHub.Tests;

public class HistoryTests : DbTest
{
    private readonly long alice;
    private readonly long bob;
    private readonly long courtA;
    private readonly long courtB;

    public HistoryTests()
    {
        alice = AddUser("alice@example.test");
        bob = AddUser("bob@example.test");
        courtA = AddFacility("Court A1", days: 12, startOffset: -5);
        courtB = AddFacility("Court B1", "Tennis", days: 12, startOffset: -5);
    }

    private long Add(long owner, long facility, int day, BookingStatus status = BookingStatus.PendingVerification) =>
        AddBooking(owner, Slots(facility, day).Take(1), status);

    [Fact]
    public async Task ABorrowerSeesOnlyTheirOwnBookingsIncludingPastOnes()
    {
        long past = Add(alice, courtA, -2, BookingStatus.Approved);
        long upcoming = Add(alice, courtA, 2);
        Add(bob, courtA, 3);

        var list = await Booking.HistoryAsync(alice, manager: false, null, null, null, null);

        Assert.Equal([past, upcoming], list.Select(v => v.Id).Order());
    }

    [Fact]
    public async Task AManagerSeesTheBookingsOfEveryone()
    {
        Add(alice, courtA, 1);
        Add(bob, courtB, 2);

        var list = await Booking.HistoryAsync(AddUser("manager@example.test", Role.Manager), manager: true, null, null, null, null);

        Assert.Equal(2, list.Count);
    }

    [Fact]
    public async Task TheNewestSubmissionComesFirst()
    {
        long older = AddBooking(alice, Slots(courtA, 1).Take(1), createdAt: DateTime.UtcNow.AddDays(-3));
        long newer = AddBooking(alice, Slots(courtA, 2).Take(1), createdAt: DateTime.UtcNow.AddDays(-1));

        var list = await Booking.HistoryAsync(alice, false, null, null, null, null);

        Assert.Equal([newer, older], list.Select(v => v.Id));
    }

    [Fact]
    public async Task ThereIsNothingToShowWithoutBookings()
    {
        Assert.Empty(await Booking.HistoryAsync(alice, false, null, null, null, null));
    }

    [Fact]
    public async Task TheStatusFilterKeepsOnlyThatStatus()
    {
        Add(alice, courtA, 1, BookingStatus.Approved);
        long rejected = Add(alice, courtA, 2, BookingStatus.Rejected);

        var list = await Booking.HistoryAsync(alice, false, BookingStatus.Rejected, null, null, null);

        Assert.Equal([rejected], list.Select(v => v.Id));
    }

    [Fact]
    public async Task TheFacilityFilterKeepsOnlyThatFacility()
    {
        Add(alice, courtA, 1);
        long onB = Add(alice, courtB, 2);

        var list = await Booking.HistoryAsync(alice, false, null, courtB, null, null);

        Assert.Equal([onB], list.Select(v => v.Id));
    }

    [Fact]
    public async Task StatusAndFacilityFiltersCombine()
    {
        Add(alice, courtA, 1, BookingStatus.Approved);
        Add(alice, courtB, 2, BookingStatus.Rejected);
        long wanted = Add(alice, courtB, 3, BookingStatus.Approved);

        var list = await Booking.HistoryAsync(alice, false, BookingStatus.Approved, courtB, null, null);

        Assert.Equal([wanted], list.Select(v => v.Id));
    }

    [Fact]
    public async Task TheDateRangeIncludesBothBoundaryDays()
    {
        Add(alice, courtA, 0);
        long first = Add(alice, courtA, 1);
        long last = Add(alice, courtA, 3);
        Add(alice, courtA, 4);

        var list = await Booking.HistoryAsync(alice, false, null, null, Today.AddDays(1), Today.AddDays(3));

        Assert.Equal([first, last], list.Select(v => v.Id).Order());
    }

    [Fact]
    public async Task AFilterNeverReturnsAnotherUsersBookings()
    {
        Add(bob, courtA, 1, BookingStatus.Approved);

        Assert.Empty(await Booking.HistoryAsync(alice, false, BookingStatus.Approved, courtA, null, null));
    }
}
