using FasorHub.Data;
using FasorHub.Models;
using Microsoft.EntityFrameworkCore;

namespace FasorHub.Services;

// Row locks taken inside a transaction. The order is always the same, so two actions cannot deadlock:
// the booking first, then its sessions ordered by id. A facility is locked before its sessions.
// The raw SQL is never composed with more LINQ, so FOR UPDATE stays on the outer query.
public static class Locks
{
    public static async Task<Booking?> BookingAsync(AppDbContext db, long id) =>
        (await db.Bookings.FromSql($"SELECT * FROM bookings WHERE id = {id} FOR UPDATE").ToListAsync()).FirstOrDefault();

    public static Task<List<TimeSlot>> SlotsOfBookingAsync(AppDbContext db, long bookingId) =>
        db.TimeSlots.FromSql($"""
            SELECT * FROM time_slots
            WHERE id IN (SELECT time_slot_id FROM booking_time_slot WHERE booking_id = {bookingId})
            ORDER BY id FOR UPDATE
            """).ToListAsync();

    public static async Task<List<TimeSlot>> SlotsByIdsAsync(AppDbContext db, IReadOnlyCollection<long> ids)
    {
        if (ids.Count == 0)
        {
            return [];
        }
        // Only the placeholders {0}, {1}, ... are written into the SQL; the ids go in as parameters
        string marks = string.Join(", ", ids.Select((_, i) => "{" + i + "}"));
        return await db.TimeSlots
            .FromSqlRaw("SELECT * FROM time_slots WHERE id IN (" + marks + ") ORDER BY id FOR UPDATE", ids.Cast<object>().ToArray())
            .ToListAsync();
    }

    public static async Task<Facility?> FacilityAsync(AppDbContext db, long id) =>
        (await db.Facilities.FromSql($"SELECT * FROM facilities WHERE id = {id} FOR UPDATE").ToListAsync()).FirstOrDefault();

    // Locks every session id of a facility in id order, so deleting it cannot deadlock with an approval
    public static Task<List<long>> SlotIdsOfFacilityAsync(AppDbContext db, long facilityId) =>
        db.Database.SqlQuery<long>($"SELECT id FROM time_slots WHERE facility_id = {facilityId} ORDER BY id FOR UPDATE").ToListAsync();

    public static async Task<FacilityType?> TypeAsync(AppDbContext db, long id) =>
        (await db.FacilityTypes.FromSql($"SELECT * FROM facility_types WHERE id = {id} FOR UPDATE").ToListAsync()).FirstOrDefault();

    // A shared lock keeps the type from being deleted while a facility is saved with it
    public static async Task<FacilityType?> TypeSharedAsync(AppDbContext db, long id) =>
        (await db.FacilityTypes.FromSql($"SELECT * FROM facility_types WHERE id = {id} FOR SHARE").ToListAsync()).FirstOrDefault();

    // Only a booking that was approved before its cancellation request holds occupied sessions; call it with the booking locked
    public static async Task ReleaseIfApprovedAsync(AppDbContext db, Booking booking)
    {
        if (booking.PreviousStatus != BookingStatus.Approved)
        {
            return;
        }
        var occupied = (await SlotsOfBookingAsync(db, booking.Id))
            .Where(s => s.Status == SlotStatus.Occupied)
            .Select(s => s.Id)
            .ToList();
        await SetSlotStatusAsync(db, occupied, SlotStatus.Available);
    }

    public static async Task SetSlotStatusAsync(AppDbContext db, IReadOnlyCollection<long> ids, SlotStatus status)
    {
        if (ids.Count == 0)
        {
            return;
        }
        await db.TimeSlots.Where(s => ids.Contains(s.Id)).ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, status));
    }
}
