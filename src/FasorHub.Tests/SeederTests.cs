using FasorHub.Models;
using FasorHub.Tests.Support;

namespace FasorHub.Tests;

public class SeederTests() : DbTest(seed: true)
{
    [Fact]
    public void SeedsAccountsFacilitiesSessionsAndBookings()
    {
        Assert.Equal(4, TestDb.Count("SELECT COUNT(*) FROM users"));
        Assert.Equal(1, TestDb.Count("SELECT COUNT(*) FROM users WHERE role = {0}", Role.Manager.ToString("D")));
        Assert.Equal(4, TestDb.Count("SELECT COUNT(*) FROM facilities"));
        Assert.Equal(4, TestDb.Count("SELECT COUNT(*) FROM facility_types"));
        Assert.Equal(560, TestDb.Count("SELECT COUNT(*) FROM time_slots"));
        Assert.Equal(13, TestDb.Count("SELECT COUNT(*) FROM bookings"));
    }

    [Fact]
    public void SeedsTheClosedAndOccupiedSessions()
    {
        Assert.Equal(6, TestDb.Count("SELECT COUNT(*) FROM time_slots WHERE status = '3'"));
        Assert.Equal(8, TestDb.Count("SELECT COUNT(*) FROM time_slots WHERE status = '2'"));
    }

    [Fact]
    public void EveryOccupiedSessionIsHeldByExactlyOneBooking()
    {
        long wrong = TestDb.Count("""
            SELECT COUNT(*) FROM time_slots ts WHERE ts.status = '2' AND
            (SELECT COUNT(*) FROM booking_time_slot bts JOIN bookings b ON b.id = bts.booking_id
             WHERE bts.time_slot_id = ts.id AND (b.status = '2' OR (b.status = '4' AND b.previous_status = '2'))) <> 1
            """);

        Assert.Equal(0, wrong);
    }

    [Fact]
    public void TwoPendingBookingsTargetTheSameAvailableSession()
    {
        Assert.Equal(1, TestDb.Count("SELECT COUNT(*) FROM (SELECT time_slot_id FROM booking_time_slot GROUP BY time_slot_id HAVING COUNT(*) >= 2) s"));
        Assert.Equal(1, TestDb.Count("""
            SELECT COUNT(*) FROM time_slots WHERE status = '1' AND id IN
            (SELECT time_slot_id FROM booking_time_slot GROUP BY time_slot_id HAVING COUNT(*) >= 2)
            """));
    }

    [Fact]
    public void SeedsOverdueBookingsForTheScheduledJob()
    {
        const string past = "EXISTS (SELECT 1 FROM booking_time_slot bts JOIN time_slots ts ON ts.id = bts.time_slot_id WHERE bts.booking_id = b.id AND ts.`date` < CURDATE())";

        Assert.Equal(1, TestDb.Count("SELECT COUNT(*) FROM bookings b WHERE b.status = '1' AND " + past));
        Assert.Equal(1, TestDb.Count("SELECT COUNT(*) FROM bookings b WHERE b.status = '4' AND " + past));
    }

    [Fact]
    public async Task SeedingAgainDoesNothingWhenUsersExist()
    {
        using var db = TestDb.NewContext();

        bool seeded = await FasorHub.Data.Seeder.SeedIfEmptyAsync(db);

        Assert.False(seeded);
        Assert.Equal(4, TestDb.Count("SELECT COUNT(*) FROM users"));
    }

    [Fact]
    public void LabelsComeFromTheMessageCatalog()
    {
        Assert.Equal("Pending Verification", BookingStatus.PendingVerification.Label());
        Assert.Equal("Occupied", SlotStatus.Occupied.Label());
        Assert.Equal("Manager", Role.Manager.Label());
    }
}
