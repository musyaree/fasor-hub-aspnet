using FasorHub.Models;
using FasorHub.Tests.Support;

namespace FasorHub.Tests;

public class ManageScheduleTests : DbTest
{
    private readonly long facility;
    private readonly List<long> slots;

    public ManageScheduleTests()
    {
        facility = AddFacility(days: 6, startOffset: -2);
        slots = Slots(facility, 1);
    }

    [Fact]
    public async Task NothingToSaveChangesNothing()
    {
        Assert.False(await Manage.SaveAsync(new Dictionary<long, SlotStatus>()));
    }

    [Fact]
    public async Task ClosingAndOpeningSessionsIsSaved()
    {
        SetSlots([slots[2]], SlotStatus.Closed);

        bool conflict = await Manage.SaveAsync(new Dictionary<long, SlotStatus>
        {
            [slots[0]] = SlotStatus.Closed,
            [slots[1]] = SlotStatus.Closed,
            [slots[2]] = SlotStatus.Available,
        });

        Assert.False(conflict);
        Assert.Equal([SlotStatus.Closed, SlotStatus.Closed, SlotStatus.Available, SlotStatus.Available], slots.Select(SlotStatusOf));
    }

    [Fact]
    public async Task AnOccupiedSessionIsLeftAloneAndTheOthersAreSaved()
    {
        SetSlots([slots[0]], SlotStatus.Occupied);

        bool conflict = await Manage.SaveAsync(new Dictionary<long, SlotStatus>
        {
            [slots[0]] = SlotStatus.Closed,
            [slots[1]] = SlotStatus.Closed,
        });

        Assert.True(conflict);
        Assert.Equal(SlotStatus.Occupied, SlotStatusOf(slots[0]));
        Assert.Equal(SlotStatus.Closed, SlotStatusOf(slots[1]));
    }

    [Fact]
    public async Task ASessionInThePastIsNotChanged()
    {
        long past = Slots(facility, -1)[0];

        bool conflict = await Manage.SaveAsync(new Dictionary<long, SlotStatus> { [past] = SlotStatus.Closed });

        Assert.True(conflict);
        Assert.Equal(SlotStatus.Available, SlotStatusOf(past));
    }

    [Fact]
    public async Task ASessionThatNoLongerExistsIsReportedAsAConflict()
    {
        bool conflict = await Manage.SaveAsync(new Dictionary<long, SlotStatus>
        {
            [slots[0]] = SlotStatus.Closed,
            [99999999] = SlotStatus.Closed,
        });

        Assert.True(conflict);
        Assert.Equal(SlotStatus.Closed, SlotStatusOf(slots[0]));
    }

    [Fact]
    public async Task OnlyAvailableOrClosedCanBeSaved()
    {
        await Assert.ThrowsAsync<ArgumentException>(() =>
            Manage.SaveAsync(new Dictionary<long, SlotStatus> { [slots[0]] = SlotStatus.Occupied }));
        Assert.Equal(SlotStatus.Available, SlotStatusOf(slots[0]));
    }

    [Fact]
    public async Task FindingASessionReturnsItOrNull()
    {
        Assert.Equal(slots[0], (await Manage.FindSlotAsync(slots[0]))!.Id);
        Assert.Null(await Manage.FindSlotAsync(99999999));
    }

    [Fact]
    public async Task AnApprovalAndASaveOnTheSameSessionEndInOneConsistentState()
    {
        long booking = AddBooking(AddUser(), [slots[0]]);

        var outcomes = await Race(2, i => i == 0
            ? Review.ApproveAsync(booking)
            : Manage.SaveAsync(new Dictionary<long, SlotStatus> { [slots[0]] = SlotStatus.Closed }));

        // Either the approval won and the save skipped the session, or the manager closed it first and the approval was refused
        if (StatusOf(booking) == BookingStatus.Approved)
        {
            Assert.Equal(SlotStatus.Occupied, SlotStatusOf(slots[0]));
            Assert.Equal("ok", outcomes[0]);
        }
        else
        {
            Assert.Equal(SlotStatus.Closed, SlotStatusOf(slots[0]));
            Assert.Equal("p15", outcomes[0]);
        }
        Assert.NotEqual(SlotStatus.Available, SlotStatusOf(slots[0]));
    }
}
