using FasorHub.Tests.Support;
using MySqlConnector;

namespace FasorHub.Tests;

// The database refuses what the rules forbid, even when the code does not check
public class DatabaseConstraintsTests : DbTest
{
    private const string NewUser = "INSERT INTO users (name, email, password, role) VALUES ('X', {0}, 'x', {1})";

    [Fact]
    public void ADuplicateEmailIsRejected()
    {
        TestDb.Exec(NewUser, "same@example.test", "1");

        Assert.Throws<MySqlException>(() => TestDb.Exec(NewUser, "same@example.test", "1"));
    }

    [Fact]
    public void ARoleOutsideTheCodesIsRejected()
    {
        Assert.Throws<MySqlException>(() => TestDb.Exec(NewUser, "x@example.test", "9"));
    }

    [Fact]
    public void ADuplicateSessionIsRejected()
    {
        long facility = AddFacility();
        const string sql = "INSERT INTO time_slots (facility_id, `date`, start_time, end_time) VALUES ({0}, '2030-01-01', '08:00', '10:00')";
        TestDb.Exec(sql, facility);

        Assert.Throws<MySqlException>(() => TestDb.Exec(sql, facility));
    }

    [Fact]
    public void ASessionStatusOutsideTheCodesIsRejected()
    {
        long facility = AddFacility();

        Assert.Throws<MySqlException>(() => TestDb.Exec(
            "INSERT INTO time_slots (facility_id, `date`, start_time, end_time, status) VALUES ({0}, '2030-01-01', '08:00', '10:00', '9')", facility));
    }

    [Fact]
    public void ABookingStatusOutsideTheCodesIsRejected()
    {
        long user = AddUser();

        Assert.Throws<MySqlException>(() => TestDb.Exec(
            "INSERT INTO bookings (user_id, organization_unit, participant_count, contact, purpose, status) VALUES ({0}, 'X', 1, '0', 'X', '9')", user));
    }

    [Fact]
    public void APreviousStatusOtherThanPendingOrApprovedIsRejected()
    {
        long user = AddUser();

        Assert.Throws<MySqlException>(() => TestDb.Exec(
            "INSERT INTO bookings (user_id, organization_unit, participant_count, contact, purpose, status, previous_status) VALUES ({0}, 'X', 1, '0', 'X', '4', '3')", user));
    }

    [Fact]
    public void AFacilityWithAnUnknownTypeIsRejected()
    {
        Assert.Throws<MySqlException>(() => TestDb.Exec("INSERT INTO facilities (name, type_id) VALUES ('X', 999999)"));
    }

    [Fact]
    public void ADuplicateTypeNameIsRejectedEvenWithADifferentCase()
    {
        TestDb.Exec("INSERT INTO facility_types (name) VALUES ('Table tennis')");

        Assert.Throws<MySqlException>(() => TestDb.Exec("INSERT INTO facility_types (name) VALUES ('TABLE TENNIS')"));
    }

    [Fact]
    public void ATypeInUseCannotBeDeleted()
    {
        AddFacility();

        Assert.Throws<MySqlException>(() => TestDb.Exec("DELETE FROM facility_types"));
    }

    [Fact]
    public void AUserWithBookingsCannotBeDeleted()
    {
        long user = AddUser();
        long facility = AddFacility(days: 2);
        AddBooking(user, Slots(facility));

        Assert.Throws<MySqlException>(() => TestDb.Exec("DELETE FROM users WHERE id = {0}", user));
    }

    [Fact]
    public void ASessionHeldByABookingCannotBeDeleted()
    {
        long facility = AddFacility(days: 2);
        AddBooking(AddUser(), Slots(facility));

        Assert.Throws<MySqlException>(() => TestDb.Exec("DELETE FROM time_slots WHERE facility_id = {0}", facility));
    }

    [Fact]
    public void DeletingABookingRemovesItsLinksButNotItsSessions()
    {
        long facility = AddFacility(days: 2);
        long booking = AddBooking(AddUser(), Slots(facility).Take(2));

        TestDb.Exec("DELETE FROM bookings WHERE id = {0}", booking);

        Assert.Equal(0, TestDb.Count("SELECT COUNT(*) FROM booking_time_slot"));
        Assert.Equal(8, TestDb.Count("SELECT COUNT(*) FROM time_slots"));
    }
}
