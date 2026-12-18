using FasorHub.Models;
using FasorHub.Services;
using FasorHub.Tests.Support;

namespace FasorHub.Tests;

public class VerificationTests : DbTest
{
    private readonly long alice;
    private readonly long bob;
    private readonly long facility;

    public VerificationTests()
    {
        alice = AddUser("alice@example.test", name: "Alice");
        bob = AddUser("bob@example.test", name: "Bob");
        facility = AddFacility(days: 8, startOffset: -3);
    }

    private long Pending(long owner, int day, params int[] index)
    {
        var slots = Slots(facility, day);
        return AddBooking(owner, index.Select(i => slots[i]));
    }

    // ---- the queue ----

    [Fact]
    public async Task TheQueueHoldsOnlyWaitingBookingsOldestFirst()
    {
        long newer = AddBooking(alice, Slots(facility, 1).Take(1), createdAt: DateTime.UtcNow.AddHours(-1));
        long older = AddBooking(bob, Slots(facility, 2).Take(1), createdAt: DateTime.UtcNow.AddHours(-9));
        AddBooking(alice, Slots(facility, 3).Take(1), BookingStatus.Approved);
        AddBooking(alice, Slots(facility, 4).Take(1), BookingStatus.Rejected);
        AddBooking(alice, Slots(facility, 5).Take(1), BookingStatus.PendingCancellation);

        var queue = await Review.QueueAsync(null);

        Assert.Equal([older, newer], queue.Select(v => v.Id));
    }

    [Fact]
    public async Task TheQueueLeavesOutBookingsWhoseDateHasPassed()
    {
        long upcoming = Pending(alice, 1, 0);
        Pending(alice, -1, 0);

        Assert.Equal([upcoming], (await Review.QueueAsync(null)).Select(v => v.Id));
    }

    [Fact]
    public async Task AQueueItemCarriesTheDetailsShownOnScreen()
    {
        Pending(alice, 1, 0, 1);

        var item = (await Review.QueueAsync(null)).Single();

        Assert.Equal("Alice", item.RequesterName);
        Assert.Equal("Court A1", item.FacilityName);
        Assert.Equal("08:00-10:00, 10:00-12:00", item.SlotRanges);
        Assert.True(item.AllAvailable);
    }

    [Fact]
    public async Task ACompetingBookingStaysInTheQueueButCannotBeApproved()
    {
        long first = Pending(alice, 1, 0);
        long second = Pending(bob, 1, 0, 1);
        await Review.ApproveAsync(first);

        var item = (await Review.QueueAsync(null)).Single();

        Assert.Equal(second, item.Id);
        Assert.False(item.AllAvailable);
    }

    [Fact]
    public async Task TheQueueIsEmptyOnceEveryBookingIsDecided()
    {
        await Review.ApproveAsync(Pending(alice, 1, 0));
        await Review.RejectAsync(Pending(bob, 2, 0), "No court");

        Assert.Empty(await Review.QueueAsync(null));
    }

    [Fact]
    public async Task TheQueueCanBeFilteredByFacility()
    {
        long other = AddFacility("Court B1", days: 4);
        long here = Pending(alice, 1, 0);
        long there = AddBooking(bob, Slots(other, 1).Take(1));

        Assert.Equal([here], (await Review.QueueAsync(facility)).Select(v => v.Id));
        Assert.Equal([there], (await Review.QueueAsync(other)).Select(v => v.Id));
        Assert.Equal(2, (await Review.QueueAsync(null)).Count);
    }

    [Fact]
    public async Task TheQueueOfAFacilityWithoutRequestsIsEmpty()
    {
        Pending(alice, 1, 0);
        long empty = AddFacility("Court C1", days: 2);

        Assert.Empty(await Review.QueueAsync(empty));
    }

    // ---- approve ----

    [Fact]
    public async Task ApprovingOccupiesEverySessionOfTheBooking()
    {
        long id = Pending(alice, 1, 0, 1, 2);
        var slots = Slots(facility, 1);

        await Review.ApproveAsync(id);

        Assert.Equal(BookingStatus.Approved, StatusOf(id));
        Assert.Equal([SlotStatus.Occupied, SlotStatus.Occupied, SlotStatus.Occupied, SlotStatus.Available], slots.Select(SlotStatusOf));
    }

    [Fact]
    public async Task ASecondBookingForTheSameSessionIsBlockedWithP15()
    {
        long first = Pending(alice, 1, 0);
        long second = Pending(bob, 1, 0, 1);
        await Review.ApproveAsync(first);

        await Fails<SlotUnavailableException>("p15", () => Review.ApproveAsync(second));

        Assert.Equal(BookingStatus.PendingVerification, StatusOf(second));
        Assert.Equal(SlotStatus.Available, SlotStatusOf(Slots(facility, 1)[1]));
    }

    [Fact]
    public async Task OneClosedSessionBlocksTheWholeBooking()
    {
        long id = Pending(alice, 1, 0, 1);
        var slots = Slots(facility, 1);
        SetSlots([slots[1]], SlotStatus.Closed);

        await Fails<SlotUnavailableException>("p15", () => Review.ApproveAsync(id));

        Assert.Equal(SlotStatus.Available, SlotStatusOf(slots[0]));
        Assert.Equal(BookingStatus.PendingVerification, StatusOf(id));
    }

    [Fact]
    public async Task ASessionInThePastCannotBeApproved()
    {
        long id = Pending(alice, -1, 0);

        await Fails<SlotUnavailableException>("p15", () => Review.ApproveAsync(id));
    }

    [Theory]
    [InlineData(BookingStatus.Approved)]
    [InlineData(BookingStatus.Rejected)]
    [InlineData(BookingStatus.PendingCancellation)]
    [InlineData(BookingStatus.Cancelled)]
    public async Task ABookingThatIsNoLongerWaitingIsNotApproved(BookingStatus status)
    {
        long id = AddBooking(alice, Slots(facility, 1).Take(1), status);

        await Fails<BookingStatusChangedException>("p30", () => Review.ApproveAsync(id));
        Assert.Equal(status, StatusOf(id));
    }

    [Fact]
    public async Task ABookingThatDoesNotExistGivesP30()
    {
        await Fails<BookingStatusChangedException>("p30", () => Review.ApproveAsync(99999999));
    }

    [Fact]
    public async Task ApprovingTwiceDoesNotTouchTheSessionsAgain()
    {
        long id = Pending(alice, 1, 0);
        await Review.ApproveAsync(id);

        await Fails<BookingStatusChangedException>("p30", () => Review.ApproveAsync(id));
        Assert.Equal(SlotStatus.Occupied, SlotStatusOf(Slots(facility, 1)[0]));
    }

    // ---- reject ----

    [Fact]
    public async Task RejectingStoresTheReasonAndLeavesTheSessionsAlone()
    {
        long id = Pending(alice, 1, 0, 1);

        await Review.RejectAsync(id, "  The court is under repair  ");

        var booking = BookingOf(id);
        Assert.Equal(BookingStatus.Rejected, booking.Status);
        Assert.Equal("The court is under repair", booking.RejectionReason);
        Assert.All(Slots(facility, 1), s => Assert.Equal(SlotStatus.Available, SlotStatusOf(s)));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public async Task RejectingNeedsAReasonAndGivesP14(string? reason)
    {
        long id = Pending(alice, 1, 0);

        await Invalid("p14", () => Review.RejectAsync(id, reason));
        Assert.Equal(BookingStatus.PendingVerification, StatusOf(id));
    }

    [Fact]
    public async Task ALongReasonIsCutAt255Characters()
    {
        long id = Pending(alice, 1, 0);

        await Review.RejectAsync(id, new string('x', 300));

        Assert.Equal(BookingReviewService.MaxReason, BookingOf(id).RejectionReason!.Length);
    }

    [Fact]
    public async Task RejectingDoesNotOverwriteABookingThatChangedStatus()
    {
        long id = Pending(alice, 1, 0);
        await Review.ApproveAsync(id);

        await Fails<BookingStatusChangedException>("p30", () => Review.RejectAsync(id, "Too late"));

        var booking = BookingOf(id);
        Assert.Equal(BookingStatus.Approved, booking.Status);
        Assert.Null(booking.RejectionReason);
    }

    // ---- concurrency ----

    [Fact]
    public async Task TwoApprovalsOfTheSameSessionLetExactlyOneWin()
    {
        for (int round = 0; round < 3; round++)
        {
            int day = round + 1;
            long a = Pending(alice, day, 0, 1);
            long b = Pending(bob, day, 1, 0);

            var outcomes = await Race(2, i => Review.ApproveAsync(i == 0 ? a : b));

            Assert.Equal(1, outcomes.Count(o => o == "ok"));
            Assert.Single(outcomes, o => o == "p15");
            Assert.Equal(1, new[] { StatusOf(a), StatusOf(b) }.Count(s => s == BookingStatus.Approved));
        }
    }

    [Fact]
    public async Task FourApprovalsOverlappingOnOneSessionLetExactlyOneWin()
    {
        var slots = Slots(facility, 1);
        var bookings = Enumerable.Range(0, 4).Select(i => AddBooking(i % 2 == 0 ? alice : bob, [slots[0], slots[(i % 3) + 1]])).ToList();

        var outcomes = await Race(bookings.Count, i => Review.ApproveAsync(bookings[i]));

        Assert.Equal(1, outcomes.Count(o => o == "ok"));
        Assert.All(outcomes.Where(o => o != "ok"), o => Assert.Equal("p15", o));
        Assert.Equal(1, bookings.Count(b => StatusOf(b) == BookingStatus.Approved));
    }

    [Fact]
    public async Task ApprovingAndRejectingTheSameBookingAtTheSameTimeEndInOneState()
    {
        long id = Pending(alice, 1, 0);

        var outcomes = await Race(2, i => i == 0 ? Review.ApproveAsync(id) : Review.RejectAsync(id, "No"));

        Assert.Equal(1, outcomes.Count(o => o == "ok"));
        Assert.Single(outcomes, o => o == "p30");
        var slot = SlotStatusOf(Slots(facility, 1)[0]);
        Assert.Equal(StatusOf(id) == BookingStatus.Approved ? SlotStatus.Occupied : SlotStatus.Available, slot);
    }
}
