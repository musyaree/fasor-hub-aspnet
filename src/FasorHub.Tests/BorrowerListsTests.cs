using FasorHub.Models;
using FasorHub.Tests.Support;

namespace FasorHub.Tests;

// The booking status page and the cancellable list: what a borrower sees of their own bookings
public class BorrowerListsTests : DbTest
{
    private readonly long alice;
    private readonly long bob;
    private readonly long facility;

    public BorrowerListsTests()
    {
        alice = AddUser("alice@example.test", name: "Alice");
        bob = AddUser("bob@example.test", name: "Bob");
        facility = AddFacility(days: 10, startOffset: -3);
    }

    [Fact]
    public async Task UpcomingShowsOnlyTheUsersOwnBookings()
    {
        long mine = AddBooking(alice, Slots(facility, 1).Take(1));
        AddBooking(bob, Slots(facility, 2).Take(1));

        var list = await Booking.UpcomingForAsync(alice);

        Assert.Equal([mine], list.Select(v => v.Id));
    }

    [Fact]
    public async Task UpcomingIsEmptyWhenThereAreNoBookings()
    {
        Assert.Empty(await Booking.UpcomingForAsync(alice));
    }

    [Fact]
    public async Task UpcomingLeavesOutBookingsWhoseDateHasPassed()
    {
        AddBooking(alice, Slots(facility, -1).Take(1));
        long today = AddBooking(alice, Slots(facility, 0).Take(1));

        var list = await Booking.UpcomingForAsync(alice);

        Assert.Equal([today], list.Select(v => v.Id));
    }

    [Fact]
    public async Task UpcomingListsTheNewestSubmissionFirst()
    {
        long older = AddBooking(alice, Slots(facility, 1).Take(1), createdAt: DateTime.UtcNow.AddHours(-5));
        long newer = AddBooking(alice, Slots(facility, 2).Take(1), createdAt: DateTime.UtcNow.AddHours(-1));

        var list = await Booking.UpcomingForAsync(alice);

        Assert.Equal([newer, older], list.Select(v => v.Id));
    }

    [Fact]
    public async Task UpcomingIncludesEveryStatus()
    {
        foreach (var (status, day) in new[] { (BookingStatus.PendingVerification, 1), (BookingStatus.Approved, 2), (BookingStatus.Rejected, 3), (BookingStatus.PendingCancellation, 4), (BookingStatus.Cancelled, 5) })
        {
            AddBooking(alice, Slots(facility, day).Take(1), status);
        }

        var list = await Booking.UpcomingForAsync(alice);

        Assert.Equal(5, list.Count);
        Assert.Equal(5, list.Select(v => v.Status).Distinct().Count());
    }

    [Fact]
    public async Task ARejectedBookingKeepsItsReason()
    {
        long id = AddBooking(alice, Slots(facility, 1).Take(1));
        await Review.RejectAsync(id, "The court is closed for repairs");

        var view = (await Booking.UpcomingForAsync(alice)).Single();

        Assert.Equal(BookingStatus.Rejected, view.Status);
        Assert.Equal("The court is closed for repairs", view.Booking.RejectionReason);
    }

    [Fact]
    public async Task EachItemCarriesWhatThePageShows()
    {
        AddBooking(alice, Slots(facility, 1).Take(2));

        var view = (await Booking.UpcomingForAsync(alice)).Single();

        Assert.Equal("Court A1", view.FacilityName);
        Assert.Equal(Today.AddDays(1), view.Date);
        Assert.Equal("08:00-10:00, 10:00-12:00", view.SlotRanges);
        Assert.Equal("Alice", view.RequesterName);
        Assert.Equal(2, view.Slots.Count);
        Assert.False(string.IsNullOrEmpty(view.SubmittedLabel));
    }

    [Fact]
    public async Task CancellableShowsOnlyPendingOrApprovedBookingsWithAFutureDate()
    {
        long pending = AddBooking(alice, Slots(facility, 1).Take(1), BookingStatus.PendingVerification);
        long approved = AddBooking(alice, Slots(facility, 2).Take(1), BookingStatus.Approved, createdAt: DateTime.UtcNow.AddHours(-1));
        AddBooking(alice, Slots(facility, 3).Take(1), BookingStatus.Rejected);
        AddBooking(alice, Slots(facility, 4).Take(1), BookingStatus.PendingCancellation);
        AddBooking(alice, Slots(facility, 5).Take(1), BookingStatus.Cancelled);
        AddBooking(alice, Slots(facility, -1).Take(1), BookingStatus.Approved);

        var list = await Booking.CancellableForAsync(alice);

        Assert.Equal([pending, approved], list.Select(v => v.Id));
    }

    [Fact]
    public async Task CancellableDoesNotShowOtherUsersBookings()
    {
        AddBooking(bob, Slots(facility, 1).Take(1));

        Assert.Empty(await Booking.CancellableForAsync(alice));
    }

    [Fact]
    public async Task CancellableIsEmptyWhenNothingCanBeCancelled()
    {
        AddBooking(alice, Slots(facility, 1).Take(1), BookingStatus.Rejected);

        Assert.Empty(await Booking.CancellableForAsync(alice));
    }
}
