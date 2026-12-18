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
    public async Task<List<BookingView>> CancellableForAsync(long userId)
    {
        var today = Clock.Today();

        // Load bookings with user, slots, and facility in one query (no N+1)
        var bookings = await db.Bookings
            .AsNoTracking()
            .Include(b => b.User)
            .Include(b => b.TimeSlots)
                .ThenInclude(s => s.Facility)
            .Where(b => b.UserId == userId &&
                        (b.Status == BookingStatus.PendingVerification || b.Status == BookingStatus.Approved))
            .OrderByDescending(b => b.CreatedAt)
            .ToListAsync();

        // Filter to bookings whose date has not passed
        return bookings
            .Select(b => BookingView.From(b, today))
            .Where(v => v is not null && v.Date >= today)
            .Cast<BookingView>()
            .ToList();
    }

    // #6: moves the booking to Pending Cancellation and keeps its previous status
    public async Task RequestCancellationAsync(long userId, long bookingId, string? reason)
    {
        // Validate reason
        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new ValidationException("p07");
        }

        await db.InTransactionAsync(async () =>
        {
            // Lock the booking first
            var booking = await Locks.BookingAsync(db, bookingId);

            // Check: booking must exist and belong to the user
            if (booking is null || booking.UserId != userId)
            {
                throw new ValidationException("p31");
            }

            // Check: booking must be PendingVerification or Approved
            if (booking.Status != BookingStatus.PendingVerification && booking.Status != BookingStatus.Approved)
            {
                throw new ValidationException("p31");
            }

            // Update status
            booking.PreviousStatus = booking.Status;
            booking.Status = BookingStatus.PendingCancellation;
            booking.CancellationReason = reason.Trim();
            booking.CancellationRequestedAt = DateTime.UtcNow;

            await db.SaveChangesAsync();
        });
    }

    // #7: a borrower sees their own bookings, a manager sees everyone's; every filter is optional
    public async Task<List<BookingView>> HistoryAsync(long userId, bool manager, BookingStatus? status, long? facilityId,
        DateOnly? start, DateOnly? end)
    {
        var today = Clock.Today();

        // Build query with filters
        var query = db.Bookings
            .AsNoTracking()
            .Include(b => b.User)
            .Include(b => b.TimeSlots)
                .ThenInclude(s => s.Facility)
            .AsQueryable();

        // Borrower sees only their own; manager sees all
        if (!manager)
        {
            query = query.Where(b => b.UserId == userId);
        }

        // Filter by status
        if (status is not null)
        {
            query = query.Where(b => b.Status == status);
        }

        // Order by newest first
        query = query.OrderByDescending(b => b.CreatedAt);

        var bookings = await query.ToListAsync();

        // Convert to views and apply date/facility filters (need slot data)
        var views = bookings
            .Select(b => BookingView.From(b, today))
            .Where(v => v is not null)
            .Cast<BookingView>()
            .ToList();

        // Filter by facility (manager only, needs slot's facility)
        if (facilityId is not null)
        {
            views = views.Where(v => v.Facility.Id == facilityId).ToList();
        }

        // Filter by date range
        if (start is not null)
        {
            views = views.Where(v => v.Date >= start).ToList();
        }
        if (end is not null)
        {
            views = views.Where(v => v.Date <= end).ToList();
        }

        return views;
    }
}
