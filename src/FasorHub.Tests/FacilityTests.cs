using FasorHub.Models;
using FasorHub.Services;
using FasorHub.Tests.Support;

namespace FasorHub.Tests;

public class FacilityTests : DbTest
{
    private readonly long futsal;

    public FacilityTests()
    {
        futsal = AddType("Futsal");
    }

    [Fact]
    public async Task CreatingAddsTheFacilityWithThirtyFiveDaysOfAvailableSessions()
    {
        long id = await Facilities.CreateAsync("Court A1", futsal, "Indoor court");

        var facility = (await Facilities.FindAsync(id))!;
        Assert.Equal("Court A1", facility.Name);
        Assert.Equal("Futsal", facility.Type.Name);
        Assert.Equal("Indoor court", facility.Description);
        Assert.Equal(35 * 4, TestDb.Count("SELECT COUNT(*) FROM time_slots WHERE facility_id = {0} AND status = '1'", id));
        Assert.Equal(1, TestDb.Count("SELECT COUNT(DISTINCT `date`) FROM time_slots WHERE facility_id = {0} AND `date` = {1}", id, Today.ToDateTime(TimeOnly.MinValue)));
    }

    [Theory]
    [InlineData("", "p38")]
    [InlineData("   ", "p38")]
    [InlineData(null, "p38")]
    public async Task ABlankNameGivesP38AndNothingIsSaved(string? name, string key)
    {
        await Invalid(key, () => Facilities.CreateAsync(name, futsal, null));

        Assert.Equal(0, TestDb.Count("SELECT COUNT(*) FROM facilities"));
        Assert.Equal(0, TestDb.Count("SELECT COUNT(*) FROM time_slots"));
    }

    [Fact]
    public async Task ANameOver50CharactersGivesP38()
    {
        await Invalid("p38", () => Facilities.CreateAsync(new string('a', 51), futsal, null));
    }

    [Fact]
    public async Task ADescriptionOver200CharactersGivesP40()
    {
        await Invalid("p40", () => Facilities.CreateAsync("Court", futsal, new string('d', 201)));
    }

    [Fact]
    public async Task NoTypeGivesP39()
    {
        await Invalid("p39", () => Facilities.CreateAsync("Court", null, null));
    }

    [Fact]
    public async Task ATypeThatNoLongerExistsGivesP39AndSavesNothing()
    {
        await Invalid("p39", () => Facilities.CreateAsync("Court", 99999999, null));

        Assert.Equal(0, TestDb.Count("SELECT COUNT(*) FROM facilities"));
    }

    [Fact]
    public async Task TheLimitsThemselvesAreAccepted()
    {
        long id = await Facilities.CreateAsync(new string('n', 50), futsal, new string('d', 200));

        var facility = (await Facilities.FindAsync(id))!;
        Assert.Equal(50, facility.Name.Length);
        Assert.Equal(200, facility.Description!.Length);
    }

    [Fact]
    public async Task TextIsTrimmedAndABlankDescriptionIsStoredAsNothing()
    {
        long id = await Facilities.CreateAsync("  Court  ", futsal, "   ");

        var facility = (await Facilities.FindAsync(id))!;
        Assert.Equal("Court", facility.Name);
        Assert.Null(facility.Description);
    }

    [Fact]
    public async Task EditingUsesTheSameValidation()
    {
        long id = AddFacility(days: 1);

        await Invalid("p38", () => Facilities.UpdateAsync(id, "", futsal, null));
        await Invalid("p39", () => Facilities.UpdateAsync(id, "Court", null, null));
        await Invalid("p39", () => Facilities.UpdateAsync(id, "Court", 99999999, null));
        await Invalid("p40", () => Facilities.UpdateAsync(id, "Court", futsal, new string('d', 201)));
    }

    [Fact]
    public async Task EditingChangesTheDetailsAndKeepsTheSessions()
    {
        long id = AddFacility(days: 3);
        long tennis = AddType("Tennis");
        long slot = Slots(id, 1)[0];
        SetSlots([slot], SlotStatus.Closed);

        await Facilities.UpdateAsync(id, "Renamed", tennis, "New description");

        var facility = (await Facilities.FindAsync(id))!;
        Assert.Equal(("Renamed", "Tennis", "New description"), (facility.Name, facility.Type.Name, facility.Description));
        Assert.Equal(12, TestDb.Count("SELECT COUNT(*) FROM time_slots WHERE facility_id = {0}", id));
        Assert.Equal(SlotStatus.Closed, SlotStatusOf(slot));
    }

    [Fact]
    public async Task EditingAFacilityThatNoLongerExistsGivesP01()
    {
        await Invalid("p01", () => Facilities.UpdateAsync(99999999, "Court", futsal, null));
    }

    [Fact]
    public async Task DeletingRemovesAFacilityWithoutBookingsTogetherWithItsSessions()
    {
        long id = AddFacility(days: 5);
        long other = AddFacility("Other", days: 2);

        await Facilities.DeleteAsync(id);

        Assert.Null(await Facilities.FindAsync(id));
        Assert.Equal(0, TestDb.Count("SELECT COUNT(*) FROM time_slots WHERE facility_id = {0}", id));
        Assert.Equal(8, TestDb.Count("SELECT COUNT(*) FROM time_slots WHERE facility_id = {0}", other));
    }

    [Theory]
    [InlineData(BookingStatus.PendingVerification)]
    [InlineData(BookingStatus.Approved)]
    [InlineData(BookingStatus.Rejected)]
    [InlineData(BookingStatus.Cancelled)]
    public async Task AFacilityThatEverHadABookingCannotBeDeleted(BookingStatus status)
    {
        long id = AddFacility(days: 3);
        AddBooking(AddUser(), Slots(id).Take(1), status);

        await Invalid("p37", () => Facilities.DeleteAsync(id));

        Assert.NotNull(await Facilities.FindAsync(id));
        Assert.Equal(12, TestDb.Count("SELECT COUNT(*) FROM time_slots WHERE facility_id = {0}", id));
    }

    [Fact]
    public async Task DeletingAFacilityThatNoLongerExistsGivesP01()
    {
        await Invalid("p01", () => Facilities.DeleteAsync(99999999));
    }

    [Fact]
    public async Task TheListShowsHowManySessionsAndBookingsEachFacilityHas()
    {
        long id = AddFacility("Court A1", days: 3);
        AddFacility("Court B1", days: 1);
        AddBooking(AddUser(), Slots(id).Take(2));

        var rows = await Facilities.ListAsync();

        Assert.Equal([("Court A1", 12, 1), ("Court B1", 4, 0)], rows.Select(r => (r.Facility.Name, r.Sessions, r.Bookings)));
    }

    [Fact]
    public async Task DeletingWhileABookingIsBeingSubmittedEndsInOneConsistentState()
    {
        long id = AddFacility(days: 3);
        long user = AddUser();
        var slot = Slots(id).Take(1).ToList();

        var outcomes = await Race(2, i => i == 0
            ? Facilities.DeleteAsync(id)
            : Booking.SubmitAsync(user, "Unit", 5, "0812", "Practice", slot));

        // Either the booking got in first and the delete was refused, or the delete won and the sessions were gone
        if (TestDb.Count("SELECT COUNT(*) FROM facilities WHERE id = {0}", id) == 1)
        {
            Assert.Equal("p37", outcomes[0]);
            Assert.Equal("ok", outcomes[1]);
            Assert.Equal(1, TestDb.Count("SELECT COUNT(*) FROM bookings"));
        }
        else
        {
            Assert.Equal("ok", outcomes[0]);
            Assert.Equal("p04", outcomes[1]);
            Assert.Equal(0, TestDb.Count("SELECT COUNT(*) FROM bookings"));
            Assert.Equal(0, TestDb.Count("SELECT COUNT(*) FROM time_slots"));
        }
    }
}
