using FasorHub.Models;
using FasorHub.Tests.Support;

namespace FasorHub.Tests;

public class RequestCancellationTests : DbTest
{
    private readonly long alice;
    private readonly long bob;
    private readonly long facility;

    public RequestCancellationTests()
    {
        alice = AddUser("alice@example.test");
        bob = AddUser("bob@example.test");
        facility = AddFacility(days: 10, startOffset: -3);
    }

    private long Add(BookingStatus status, int day = 2, long? owner = null) =>
        AddBooking(owner ?? alice, Slots(facility, day).Take(1), status);

    [Fact]
    public async Task APendingBookingMovesToPendingCancellation()
    {
        long id = Add(BookingStatus.PendingVerification);

        await Booking.RequestCancellationAsync(alice, id, "Changed plans");

        var booking = BookingOf(id);
        Assert.Equal(BookingStatus.PendingCancellation, booking.Status);
        Assert.Equal(BookingStatus.PendingVerification, booking.PreviousStatus);
        Assert.Equal("Changed plans", booking.CancellationReason);
        Assert.NotNull(booking.CancellationRequestedAt);
    }

    [Fact]
    public async Task AnApprovedBookingRemembersItWasApproved()
    {
        long id = Add(BookingStatus.Approved);

        await Booking.RequestCancellationAsync(alice, id, "Rain");

        Assert.Equal(BookingStatus.Approved, BookingOf(id).PreviousStatus);
    }

    [Fact]
    public async Task TheReasonIsTrimmed()
    {
        long id = Add(BookingStatus.PendingVerification);

        await Booking.RequestCancellationAsync(alice, id, "  Rain  ");

        Assert.Equal("Rain", BookingOf(id).CancellationReason);
    }

    [Fact]
    public async Task RequestingDoesNotReleaseTheSessionsYet()
    {
        long id = Add(BookingStatus.Approved);
        long slot = Slots(facility, 2)[0];
        SetSlots([slot], SlotStatus.Occupied);

        await Booking.RequestCancellationAsync(alice, id, "Rain");

        Assert.Equal(SlotStatus.Occupied, SlotStatusOf(slot));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public async Task AMissingReasonGivesP07(string? reason)
    {
        long id = Add(BookingStatus.PendingVerification);

        await Invalid("p07", () => Booking.RequestCancellationAsync(alice, id, reason));
        Assert.Equal(BookingStatus.PendingVerification, StatusOf(id));
    }

    [Theory]
    [InlineData(BookingStatus.Rejected)]
    [InlineData(BookingStatus.PendingCancellation)]
    [InlineData(BookingStatus.Cancelled)]
    public async Task ABookingThatCannotBeCancelledAnyMoreGivesP31(BookingStatus status)
    {
        long id = Add(status);

        await Invalid("p31", () => Booking.RequestCancellationAsync(alice, id, "Reason"));
        Assert.Equal(status, StatusOf(id));
    }

    [Fact]
    public async Task AnotherUsersBookingGivesP31()
    {
        long id = Add(BookingStatus.PendingVerification, owner: bob);

        await Invalid("p31", () => Booking.RequestCancellationAsync(alice, id, "Reason"));
        Assert.Equal(BookingStatus.PendingVerification, StatusOf(id));
    }

    [Fact]
    public async Task ABookingThatDoesNotExistGivesP31()
    {
        await Invalid("p31", () => Booking.RequestCancellationAsync(alice, 99999999, "Reason"));
    }

    [Fact]
    public async Task ARequestSentTwiceAtTheSameTimeSucceedsOnce()
    {
        long id = Add(BookingStatus.Approved);

        var outcomes = await Race(4, _ => Booking.RequestCancellationAsync(alice, id, "Rain"));

        Assert.Equal(1, outcomes.Count(o => o == "ok"));
        Assert.All(outcomes.Where(o => o != "ok"), o => Assert.Equal("p31", o));
        Assert.Equal(BookingStatus.Approved, BookingOf(id).PreviousStatus);
    }

    [Fact]
    public async Task AManagerRejectionAndACancellationRequestAtTheSameTimeEndInOneState()
    {
        long id = Add(BookingStatus.PendingVerification);

        var outcomes = await Race(2, i => i == 0
            ? Booking.RequestCancellationAsync(alice, id, "Rain")
            : Review.RejectAsync(id, "No court"));

        var status = StatusOf(id);
        Assert.Contains(status, new[] { BookingStatus.Rejected, BookingStatus.PendingCancellation });
        // Whoever came second is told the booking changed
        Assert.Equal(1, outcomes.Count(o => o == "ok"));
        Assert.Contains(outcomes.Single(o => o != "ok"), new[] { "p30", "p31" });
    }
}
