using FasorHub.Models;
using FasorHub.Services;
using FasorHub.Tests.Support;

namespace FasorHub.Tests;

// The hourly job: pending bookings whose date has passed are rejected, pending cancellations are completed
public class ExpireOverdueTests : DbTest
{
    private readonly long alice;
    private readonly long facility;

    public ExpireOverdueTests()
    {
        alice = AddUser("alice@example.test");
        facility = AddFacility(days: 8, startOffset: -4);
    }

    private long Overdue(BookingStatus status, BookingStatus? previous = null, int day = -2)
    {
        var slots = Slots(facility, day).Take(1).ToList();
        if (previous == BookingStatus.Approved)
        {
            SetSlots(slots, SlotStatus.Occupied);
        }
        return AddBooking(alice, slots, status, previous, cancelRequestedAt: previous is null ? null : DateTime.UtcNow.AddDays(-3));
    }

    [Fact]
    public async Task AnOverduePendingBookingIsRejectedWithTheStandardReason()
    {
        long id = Overdue(BookingStatus.PendingVerification);

        Assert.Equal(1, await Review.ExpireAllOverdueAsync());

        var booking = BookingOf(id);
        Assert.Equal(BookingStatus.Rejected, booking.Status);
        Assert.Equal(Messages.Get("p26"), booking.RejectionReason);
    }

    [Fact]
    public async Task AnOverdueCancellationOfAnApprovedBookingReleasesItsSession()
    {
        long id = Overdue(BookingStatus.PendingCancellation, BookingStatus.Approved);
        long slot = Slots(facility, -2)[0];

        await Review.ExpireAllOverdueAsync();

        Assert.Equal(BookingStatus.Cancelled, StatusOf(id));
        Assert.Equal(SlotStatus.Available, SlotStatusOf(slot));
    }

    [Fact]
    public async Task AnOverdueCancellationOfAPendingBookingChangesNoSession()
    {
        long id = Overdue(BookingStatus.PendingCancellation, BookingStatus.PendingVerification);
        long slot = Slots(facility, -2)[0];
        SetSlots([slot], SlotStatus.Closed);

        await Review.ExpireAllOverdueAsync();

        Assert.Equal(BookingStatus.Cancelled, StatusOf(id));
        Assert.Equal(SlotStatus.Closed, SlotStatusOf(slot));
    }

    [Theory]
    [InlineData(BookingStatus.Approved)]
    [InlineData(BookingStatus.Rejected)]
    [InlineData(BookingStatus.Cancelled)]
    public async Task OtherBookingsInThePastAreLeftAlone(BookingStatus status)
    {
        long id = Overdue(status);

        Assert.Equal(0, await Review.ExpireAllOverdueAsync());
        Assert.Equal(status, StatusOf(id));
    }

    [Fact]
    public async Task UpcomingBookingsAreLeftAlone()
    {
        long pending = Overdue(BookingStatus.PendingVerification, day: 2);
        long cancelling = Overdue(BookingStatus.PendingCancellation, BookingStatus.Approved, day: 3);

        Assert.Equal(0, await Review.ExpireAllOverdueAsync());
        Assert.Equal(BookingStatus.PendingVerification, StatusOf(pending));
        Assert.Equal(BookingStatus.PendingCancellation, StatusOf(cancelling));
    }

    [Fact]
    public async Task ABookingOfTodayIsNotOverdueYet()
    {
        long id = Overdue(BookingStatus.PendingVerification, day: 0);

        Assert.Equal(0, await Review.ExpireAllOverdueAsync());
        Assert.Equal(BookingStatus.PendingVerification, StatusOf(id));
    }

    [Fact]
    public async Task ABookingBecomesOverdueOnlyAfterMidnightInJakarta()
    {
        long id = Overdue(BookingStatus.PendingVerification, day: 0);

        // 16:59 UTC is 23:59 in Jakarta, still the same day; one minute later it is the next day
        var today = Today;
        Clock.FixAt(today.ToDateTime(new TimeOnly(16, 59)));
        Assert.Equal(0, await Review.ExpireAllOverdueAsync());
        Assert.Equal(BookingStatus.PendingVerification, StatusOf(id));

        Clock.FixAt(today.ToDateTime(new TimeOnly(17, 0)));
        Assert.Equal(1, await Review.ExpireAllOverdueAsync());
        Assert.Equal(BookingStatus.Rejected, StatusOf(id));
    }

    [Fact]
    public async Task RunningTwiceGivesTheSameResult()
    {
        Overdue(BookingStatus.PendingVerification);
        Overdue(BookingStatus.PendingCancellation, BookingStatus.Approved, day: -3);

        Assert.Equal(2, await Review.ExpireAllOverdueAsync());
        Assert.Equal(0, await Review.ExpireAllOverdueAsync());
    }

    [Fact]
    public async Task ExpiringOneBookingReportsWhetherItChangedAnything()
    {
        long overdue = Overdue(BookingStatus.PendingVerification);
        long upcoming = Overdue(BookingStatus.PendingVerification, day: 2);

        Assert.True(await Review.ExpireOverdueAsync(overdue));
        Assert.False(await Review.ExpireOverdueAsync(overdue));
        Assert.False(await Review.ExpireOverdueAsync(upcoming));
        Assert.False(await Review.ExpireOverdueAsync(99999999));
    }

    [Fact]
    public async Task TwoRunsAtTheSameTimeChangeEachBookingOnce()
    {
        long a = Overdue(BookingStatus.PendingVerification, day: -3);
        long b = Overdue(BookingStatus.PendingCancellation, BookingStatus.Approved, day: -2);

        var changed = new int[2];
        var outcomes = await Race(2, async i => changed[i] = await Review.ExpireAllOverdueAsync());

        Assert.All(outcomes, o => Assert.Equal("ok", o));
        Assert.Equal(2, changed.Sum());
        Assert.Equal(BookingStatus.Rejected, StatusOf(a));
        Assert.Equal(BookingStatus.Cancelled, StatusOf(b));
    }
}
