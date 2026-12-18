using FasorHub.Models;
using FasorHub.Services;
using FasorHub.Tests.Support;

namespace FasorHub.Tests;

public class SubmitBookingTests : DbTest
{
    private readonly long user;
    private readonly long facility;
    private readonly List<long> slots;

    public SubmitBookingTests()
    {
        user = AddUser("borrower@example.test");
        facility = AddFacility(days: 4);
        slots = Slots(facility, 1);
    }

    private Task<long> Submit(IReadOnlyCollection<long> ids, string? unit = "Informatics", int people = 10, string? contact = "0812", string? purpose = "Practice") =>
        Booking.SubmitAsync(user, unit, people, contact, purpose, ids);

    [Fact]
    public async Task OneSessionIsAccepted()
    {
        long id = await Submit([slots[0]]);

        var booking = BookingOf(id);
        Assert.Equal(BookingStatus.PendingVerification, booking.Status);
        Assert.Equal(user, booking.UserId);
        Assert.Equal(1, TestDb.Count("SELECT COUNT(*) FROM booking_time_slot WHERE booking_id = {0}", id));
    }

    [Fact]
    public async Task FourSessionsAreAccepted()
    {
        long id = await Submit(slots);

        Assert.Equal(4, TestDb.Count("SELECT COUNT(*) FROM booking_time_slot WHERE booking_id = {0}", id));
    }

    [Fact]
    public async Task SubmittingDoesNotOccupyTheSessions()
    {
        await Submit(slots);

        Assert.All(slots, s => Assert.Equal(SlotStatus.Available, SlotStatusOf(s)));
    }

    [Fact]
    public async Task TheDetailsAreTrimmedAndStored()
    {
        long id = await Submit([slots[0]], unit: "  Futsal Club ", people: 22, contact: " 0812 ", purpose: " Friendly match ");

        var booking = BookingOf(id);
        Assert.Equal("Futsal Club", booking.OrganizationUnit);
        Assert.Equal(22, booking.ParticipantCount);
        Assert.Equal("0812", booking.Contact);
        Assert.Equal("Friendly match", booking.Purpose);
    }

    [Fact]
    public async Task MoreThanFourSessionsGiveP03AndSaveNothing()
    {
        var five = Slots(facility, 1).Concat(Slots(facility, 2)).Take(5).ToList();

        await Invalid("p03", () => Submit(five));
        Assert.Equal(0, TestDb.Count("SELECT COUNT(*) FROM bookings"));
    }

    [Fact]
    public async Task NoSessionsGiveP03() => await Invalid("p03", () => Submit([]));

    [Fact]
    public async Task NullSessionsGiveP03() => await Invalid("p03", () => Submit(null!));

    [Theory]
    [InlineData("", 10, "0812", "Practice")]
    [InlineData("  ", 10, "0812", "Practice")]
    [InlineData(null, 10, "0812", "Practice")]
    [InlineData("Unit", 0, "0812", "Practice")]
    [InlineData("Unit", -3, "0812", "Practice")]
    [InlineData("Unit", 10, "", "Practice")]
    [InlineData("Unit", 10, null, "Practice")]
    [InlineData("Unit", 10, "0812", "")]
    [InlineData("Unit", 10, "0812", null)]
    public async Task IncompleteDetailsGiveP03(string? unit, int people, string? contact, string? purpose)
    {
        await Invalid("p03", () => Submit([slots[0]], unit, people, contact, purpose));
        Assert.Equal(0, TestDb.Count("SELECT COUNT(*) FROM bookings"));
    }

    [Fact]
    public async Task AnOccupiedSessionGivesP04()
    {
        SetSlots([slots[1]], SlotStatus.Occupied);

        await Invalid("p04", () => Submit([slots[0], slots[1]]));
        Assert.Equal(0, TestDb.Count("SELECT COUNT(*) FROM bookings"));
    }

    [Fact]
    public async Task AClosedSessionGivesP04()
    {
        SetSlots([slots[0]], SlotStatus.Closed);

        await Invalid("p04", () => Submit([slots[0]]));
    }

    [Fact]
    public async Task ASessionInThePastGivesP04()
    {
        long past = AddFacility("Past court", days: 3, startOffset: -3);

        await Invalid("p04", () => Submit(Slots(past, -1).Take(1).ToList()));
    }

    [Fact]
    public async Task SessionsOfTwoFacilitiesGiveP04()
    {
        long other = AddFacility("Other court", days: 4);

        await Invalid("p04", () => Submit([slots[0], Slots(other, 1)[0]]));
    }

    [Fact]
    public async Task SessionsOfTwoDaysGiveP04()
    {
        await Invalid("p04", () => Submit([slots[0], Slots(facility, 2)[0]]));
    }

    [Fact]
    public async Task ASessionThatDoesNotExistGivesP04()
    {
        await Invalid("p04", () => Submit([slots[0], 99999999]));
    }

    [Fact]
    public async Task TwoUsersMayRequestTheSameSessionAndBothStayPending()
    {
        long second = AddUser("second@example.test");

        long a = await Submit([slots[0]]);
        long b = await Booking.SubmitAsync(second, "Other", 5, "0813", "Match", [slots[0]]);

        Assert.NotEqual(a, b);
        Assert.Equal(BookingStatus.PendingVerification, StatusOf(a));
        Assert.Equal(BookingStatus.PendingVerification, StatusOf(b));
    }

    [Fact]
    public async Task EightSimultaneousRequestsForOneSessionAllSucceedWithoutDeadlock()
    {
        var outcomes = await Race(8, _ => Submit([slots[0], slots[1]]));

        Assert.All(outcomes, o => Assert.Equal("ok", o));
        Assert.Equal(8, TestDb.Count("SELECT COUNT(*) FROM bookings"));
    }

    [Fact]
    public async Task ARequestAndAnApprovalAtTheSameTimeLeaveOneConsistentResult()
    {
        long pending = AddBooking(AddUser("other@example.test"), [slots[0]]);

        var outcomes = await Race(2, i => i == 0 ? Submit([slots[0]]) : Review.ApproveAsync(pending));

        // Approving never fails here; the new request either got in before the lock or was refused after it
        Assert.Equal("ok", outcomes[1]);
        Assert.Contains(outcomes[0], new[] { "ok", "p04" });
        Assert.Equal(SlotStatus.Occupied, SlotStatusOf(slots[0]));
    }
}
