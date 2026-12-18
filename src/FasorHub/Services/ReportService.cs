using FasorHub.Data;
using FasorHub.Models;
using FasorHub.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace FasorHub.Services;

// Booking activity and facility usage for a period (issue #8)
public class ReportService(AppDbContext db)
{
    private readonly AppDbContext db = db;

    public Task<List<Facility>> FacilitiesAsync() =>
        db.Facilities.AsNoTracking().OrderBy(f => f.Name).ToListAsync();

    // Status totals, booking details, and approved-only facility usage; P19 for a bad period, P20 when it is empty
    public async Task<Report> GenerateAsync(DateOnly start, DateOnly end, long? facilityId)
    {
        // Load all bookings in the period with their slots
        var bookingsQuery = db.Bookings
            .AsNoTracking()
            .Include(b => b.User)
            .Include(b => b.TimeSlots)
                .ThenInclude(s => s.Facility)
            .AsQueryable();

        var allBookings = await bookingsQuery.ToListAsync();

        // Filter bookings by date range (booking date is from first slot)
        var bookingsInPeriod = allBookings
            .Where(b => b.TimeSlots.Count > 0)
            .Select(b => new
            {
                Booking = b,
                Date = b.TimeSlots.Min(s => s.Date),
                FacilityId = b.TimeSlots[0].FacilityId,
                FacilityName = b.TimeSlots[0].Facility.Name,
                SessionCount = b.TimeSlots.Count
            })
            .Where(b => b.Date >= start && b.Date <= end)
            .ToList();

        // Filter by facility if specified
        if (facilityId is not null)
        {
            bookingsInPeriod = bookingsInPeriod.Where(b => b.FacilityId == facilityId).ToList();
        }

        // Status counts
        var statusCounts = bookingsInPeriod
            .GroupBy(b => b.Booking.Status)
            .Select(g => new StatusCount(g.Key, g.Count()))
            .OrderBy(sc => (int)sc.Status)
            .ToList();

        // Booking details
        var details = bookingsInPeriod
            .OrderByDescending(b => b.Date)
            .ThenByDescending(b => b.Booking.CreatedAt)
            .Select(b => new ReportBooking(
                b.Booking,
                b.Booking.User.Name,
                b.FacilityName,
                b.Date,
                b.SessionCount))
            .ToList();

        // Facility usage - only approved bookings, closed slots not counted in denominator
        var approvedBookings = bookingsInPeriod
            .Where(b => b.Booking.Status == BookingStatus.Approved)
            .ToList();

        // Get all slots in the period for facilities
        var slotsInPeriod = await db.TimeSlots
            .AsNoTracking()
            .Include(s => s.Facility)
            .Where(s => s.Date >= start && s.Date <= end)
            .ToListAsync();

        if (facilityId is not null)
        {
            slotsInPeriod = slotsInPeriod.Where(s => s.FacilityId == facilityId).ToList();
        }

        // Group by facility and calculate usage
        var facilityUsage = slotsInPeriod
            .GroupBy(s => new { s.FacilityId, s.Facility.Name })
            .Select(g =>
            {
                // Bookable = not closed
                int bookable = g.Count(s => s.Status != SlotStatus.Closed);
                // Occupied = status is Occupied
                int occupied = g.Count(s => s.Status == SlotStatus.Occupied);
                // Booking count = approved bookings for this facility
                int bookingCount = approvedBookings.Count(b => b.FacilityId == g.Key.FacilityId);
                return new FacilityUsage(g.Key.FacilityId, g.Key.Name, bookingCount, occupied, bookable);
            })
            .OrderBy(f => f.FacilityName)
            .ToList();

        return new Report(details, statusCounts, facilityUsage);
    }
}
