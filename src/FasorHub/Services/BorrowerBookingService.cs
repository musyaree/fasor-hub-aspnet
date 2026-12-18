using FasorHub.Data;
using FasorHub.Models;
using FasorHub.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace FasorHub.Services;

// Everything a borrower does with bookings (Lane A). Each method names the issue that fills it in.
public class BorrowerBookingService(AppDbContext db)
{
    private readonly AppDbContext db = db;

    // #4: one to four sessions of one facility on one date; locks the sessions by id, then saves in one transaction
    public async Task<long> SubmitAsync(long userId, string? unit, int participants, string? contact, string? purpose,
        IReadOnlyCollection<long> slotIds)
    {
        // Input validation before the transaction
        if (string.IsNullOrWhiteSpace(unit) || string.IsNullOrWhiteSpace(contact) ||
            string.IsNullOrWhiteSpace(purpose) || participants < 1)
        {
            throw new ValidationException("p03");
        }
        if (slotIds is null || slotIds.Count == 0 || slotIds.Count > 4)
        {
            throw new ValidationException("p03");
        }

        var today = Clock.Today();

        return await db.InTransactionAsync(async () =>
        {
            // Lock slots in id order to prevent deadlock
            var slots = await Locks.SlotsByIdsAsync(db, slotIds);

            // Check: all requested slots must exist
            if (slots.Count != slotIds.Count)
            {
                throw new ValidationException("p04");
            }

            // Check: all slots must be from the same facility and same date
            long facilityId = slots[0].FacilityId;
            DateOnly date = slots[0].Date;
            if (slots.Any(s => s.FacilityId != facilityId || s.Date != date))
            {
                throw new ValidationException("p04");
            }

            // Check: all slots must be available (not past, not occupied, not closed)
            if (slots.Any(s => !s.IsAvailable(today)))
            {
                throw new ValidationException("p04");
            }

            // Create the booking
            var booking = new Booking
            {
                UserId = userId,
                OrganizationUnit = unit!.Trim(),
                ParticipantCount = participants,
                Contact = contact!.Trim(),
                Purpose = purpose!.Trim(),
                Status = BookingStatus.PendingVerification,
                CreatedAt = DateTime.UtcNow,
            };
            db.Bookings.Add(booking);

            // Link the slots to the booking (many-to-many)
            foreach (var slot in slots)
            {
                booking.TimeSlots.Add(slot);
            }

            await db.SaveChangesAsync();
            return booking.Id;
        });
    }

    // #5: the user's bookings dated today or later, newest first
    public async Task<List<BookingView>> UpcomingForAsync(long userId)
    {
        var today = Clock.Today();

        // Load bookings with user, slots, and facility in one query (no N+1)
        var bookings = await db.Bookings
            .AsNoTracking()
            .Include(b => b.User)
            .Include(b => b.TimeSlots)
                .ThenInclude(s => s.Facility)
            .Where(b => b.UserId == userId)
            .OrderByDescending(b => b.CreatedAt)
            .ToListAsync();

        // Filter to bookings whose date is today or later, and convert to views
        return bookings
            .Select(b => BookingView.From(b, today))
            .Where(v => v is not null && v.Date >= today)
            .Cast<BookingView>()
            .ToList();
    }

    // #6: pending or approved bookings of the user whose date has not passed
    public Task<List<BookingView>> CancellableForAsync(long userId) =>
        throw new NotImplementedException("Issue #6");

    // #6: moves the booking to Pending Cancellation and keeps its previous status
    public Task RequestCancellationAsync(long userId, long bookingId, string? reason) =>
        throw new NotImplementedException("Issue #6");

    // #7: a borrower sees their own bookings, a manager sees everyone's; every filter is optional
    public Task<List<BookingView>> HistoryAsync(long userId, bool manager, BookingStatus? status, long? facilityId,
        DateOnly? start, DateOnly? end) =>
        throw new NotImplementedException("Issue #7");
}
