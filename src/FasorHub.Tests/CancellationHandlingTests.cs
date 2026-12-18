using FasorHub.Models;
using FasorHub.Services;
using FasorHub.Tests.Support;

namespace FasorHub.Tests;

// What a manager does with cancellation requests
public class CancellationHandlingTests : DbTest
{
    private readonly long alice;
    private readonly long facility;

    public CancellationHandlingTests()
    {
        alice = AddUser("alice@example.test", name: "Alice");
        facility = AddFacility(days: 8, startOffset: -3);
    }

    // A booking waiting for its cancellation to be confirmed; an approved one holds its sessions
    private long Requested(int day, BookingStatus previous, int count = 1, DateTime? requestedAt = null, long? onFacility = null)
    {
        var slots = Slots(onFacility ?? facility, day).Take(count).ToList();
        if (previous == BookingStatus.Approved)
        {
            SetSlots(slots, SlotStatus.Occupied);
        }
        return AddBooking(alice, slots, BookingStatus.PendingCancellation, previous, cancelRequestedAt: requestedAt ?? DateTime.UtcNow, cancelReason: "Rain");
    }

    [Fact]
    public async Task TheQueueHoldsUpcomingRequestsInTheOrderTheyWereSent()
    {
        long later = Requested(2, BookingStatus.Approved, requestedAt: DateTime.UtcNow.AddHours(-1));
        long earlier = Requested(3, BookingStatus.PendingVerification, requestedAt: DateTime.UtcNow.AddHours(-6));
        Requested(-1, BookingStatus.Approved);
        AddBooking(alice, Slots(facility, 4).Take(1), BookingStatus.Approved);

        var queue = await Review.CancellationQueueAsync(null);

        Assert.Equal([earlier, later], queue.Select(v => v.Id));
    }

    [Fact]
    public async Task AQueueItemShowsWhenTheRequestWasSentAndTheStatusBefore()
    {
        DateTime sent = new(2031, 5, 4, 9, 30, 0);
        Requested(2, BookingStatus.Approved, requestedAt: sent);

        var item = (await Review.CancellationQueueAsync(null)).Single();

        Assert.Equal(sent, item.ListedAt);
        Assert.Equal(BookingStatus.Approved, item.Booking.PreviousStatus);
        Assert.Equal("Rain", item.Booking.CancellationReason);
    }

    [Fact]
    public async Task TheQueueCanBeFilteredByFacilityAndMayBeEmpty()
    {
        long other = AddFacility("Court B1", days: 4);
        long here = Requested(2, BookingStatus.Approved);
        long there = Requested(2, BookingStatus.PendingVerification, onFacility: other);
        long empty = AddFacility("Court C1", days: 3);

        Assert.Equal([here], (await Review.CancellationQueueAsync(facility)).Select(v => v.Id));
        Assert.Equal([there], (await Review.CancellationQueueAsync(other)).Select(v => v.Id));
        Assert.Empty(await Review.CancellationQueueAsync(empty));
    }

    [Fact]
    public async Task ConfirmingACancellationOfAnApprovedBookingReleasesItsSessions()
    {
        long id = Requested(2, BookingStatus.Approved, count: 3);
        var slots = Slots(facility, 2);

        await Review.ConfirmCancellationAsync(id);

        Assert.Equal(BookingStatus.Cancelled, StatusOf(id));
        Assert.Equal([SlotStatus.Available, SlotStatus.Available, SlotStatus.Available, SlotStatus.Available], slots.Select(SlotStatusOf));
    }

    [Fact]
    public async Task ConfirmingACancellationOfAPendingBookingChangesNoSession()
    {
        long approved = AddBooking(alice, Slots(facility, 3).Take(1), BookingStatus.Approved);
        SetSlots(Slots(facility, 3).Take(1), SlotStatus.Occupied);
        long pending = Requested(3, BookingStatus.PendingVerification, count: 2);
        // the pending one shares the first session with the approved booking, which must stay occupied

        await Review.ConfirmCancellationAsync(pending);

        Assert.Equal(BookingStatus.Cancelled, StatusOf(pending));
        Assert.Equal(BookingStatus.Approved, StatusOf(approved));
        Assert.Equal(SlotStatus.Occupied, SlotStatusOf(Slots(facility, 3)[0]));
    }

    [Fact]
    public async Task OnlyOccupiedSessionsAreReleasedSoAClosedOneStaysClosed()
    {
        long id = Requested(2, BookingStatus.Approved, count: 2);
        var slots = Slots(facility, 2);
        SetSlots([slots[1]], SlotStatus.Closed);

        await Review.ConfirmCancellationAsync(id);

        Assert.Equal(SlotStatus.Available, SlotStatusOf(slots[0]));
        Assert.Equal(SlotStatus.Closed, SlotStatusOf(slots[1]));
    }

    [Theory]
    [InlineData(BookingStatus.PendingVerification)]
    [InlineData(BookingStatus.Approved)]
    [InlineData(BookingStatus.Rejected)]
    [InlineData(BookingStatus.Cancelled)]
    public async Task ABookingThatIsNotAwaitingCancellationGivesP32(BookingStatus status)
    {
        long id = AddBooking(alice, Slots(facility, 2).Take(1), status);

        await Fails<BookingStatusChangedException>("p32", () => Review.ConfirmCancellationAsync(id));
        Assert.Equal(status, StatusOf(id));
    }

    [Fact]
    public async Task ARequestThatDoesNotExistGivesP32()
    {
        await Fails<BookingStatusChangedException>("p32", () => Review.ConfirmCancellationAsync(99999999));
    }

    [Fact]
    public async Task AProcessedRequestIsNotAppliedAgainAndKeepsAnotherBookingsSession()
    {
        long id = Requested(2, BookingStatus.Approved);
        long slot = Slots(facility, 2)[0];
        await Review.ConfirmCancellationAsync(id);
        long next = AddBooking(alice, [slot]);
        await Review.ApproveAsync(next);

        await Fails<BookingStatusChangedException>("p32", () => Review.ConfirmCancellationAsync(id));

        Assert.Equal(SlotStatus.Occupied, SlotStatusOf(slot));
        Assert.Equal(BookingStatus.Approved, StatusOf(next));
    }

    [Fact]
    public async Task ASessionCanBeBookedAgainAfterTheCancellationIsConfirmed()
    {
        long id = Requested(2, BookingStatus.Approved);
        long slot = Slots(facility, 2)[0];
        await Review.ConfirmCancellationAsync(id);

        long again = await Booking.SubmitAsync(alice, "Unit", 5, "0812", "Practice", [slot]);

        Assert.Equal(BookingStatus.PendingVerification, StatusOf(again));
    }

    [Fact]
    public async Task FourManagersConfirmingTheSameRequestReleaseItOnce()
    {
        long id = Requested(2, BookingStatus.Approved);

        var outcomes = await Race(4, _ => Review.ConfirmCancellationAsync(id));

        Assert.Equal(1, outcomes.Count(o => o == "ok"));
        Assert.All(outcomes.Where(o => o != "ok"), o => Assert.Equal("p32", o));
        Assert.Equal(SlotStatus.Available, SlotStatusOf(Slots(facility, 2)[0]));
    }
}
