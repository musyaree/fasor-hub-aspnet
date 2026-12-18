using FasorHub.Data;
using FasorHub.Models;
using FasorHub.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace FasorHub.Services;

// Everything a manager decides about bookings (Lane B). Each method names the issue that fills it in.
public class BookingReviewService(AppDbContext db, ILogger<BookingReviewService> log)
{
    private readonly AppDbContext db = db;
    private readonly ILogger<BookingReviewService> log = log;

    public const int MaxReason = 255;

    // #10: pending bookings whose date has not passed, oldest first, optionally of one facility
    public async Task<List<BookingView>> QueueAsync(long? facilityId)
    {
        var today = Clock.Today();
        var query = db.Bookings.AsNoTracking()
            .Include(b => b.User)
            .Include(b => b.TimeSlots).ThenInclude(s => s.Facility)
            .Where(b => b.Status == BookingStatus.PendingVerification && !b.TimeSlots.Any(s => s.Date < today));
        if (facilityId is not null)
        {
            query = query.Where(b => b.TimeSlots.Any(s => s.FacilityId == facilityId));
        }
        var bookings = await query.AsSplitQuery().OrderBy(b => b.CreatedAt).ThenBy(b => b.Id).ToListAsync();
        return bookings.Select(b => BookingView.From(b, today)).OfType<BookingView>().ToList();
    }

    // #10: occupies every session of the booking or none; locks the booking, then its sessions
    public Task ApproveAsync(long bookingId)
    {
        var today = Clock.Today();
        return db.InTransactionAsync(async () =>
        {
            var booking = await LockPendingAsync(bookingId);
            var slots = await Locks.SlotsOfBookingAsync(db, booking.Id);
            if (slots.Count == 0 || slots.Any(s => !s.IsAvailable(today)))
            {
                throw new SlotUnavailableException("p15");
            }
            foreach (var slot in slots)
            {
                slot.Status = SlotStatus.Occupied;
            }
            booking.Status = BookingStatus.Approved;
            await db.SaveChangesAsync();
        });
    }

    // #10: records the reason; a pending booking never held its sessions
    public Task RejectAsync(long bookingId, string? reason)
    {
        string clean = reason?.Trim() ?? "";
        if (clean.Length == 0)
        {
            throw new ValidationException("p14");
        }
        if (clean.Length > MaxReason)
        {
            clean = clean[..MaxReason];
        }
        return db.InTransactionAsync(async () =>
        {
            var booking = await LockPendingAsync(bookingId);
            booking.Status = BookingStatus.Rejected;
            booking.RejectionReason = clean;
            await db.SaveChangesAsync();
        });
    }

    // Locks the booking and fails when it is gone or no longer waiting for verification
    private async Task<Booking> LockPendingAsync(long bookingId)
    {
        var booking = await Locks.BookingAsync(db, bookingId);
        if (booking is null || booking.Status != BookingStatus.PendingVerification)
        {
            throw new BookingStatusChangedException("p30");
        }
        return booking;
    }

    // #12: cancellation requests whose date has not passed, in the order they were requested
    public async Task<List<BookingView>> CancellationQueueAsync(long? facilityId)
    {
        var today = Clock.Today();
        var bookings = await db.Bookings.AsNoTracking()
            .Include(b => b.User)
            .Include(b => b.TimeSlots).ThenInclude(s => s.Facility)
            .Where(b => b.Status == BookingStatus.PendingCancellation
                && b.TimeSlots.Any(s => s.Date >= today && (facilityId == null || s.FacilityId == facilityId)))
            .AsSplitQuery()
            .OrderBy(b => b.CancellationRequestedAt).ThenBy(b => b.Id)
            .ToListAsync();
        return bookings.Select(b => BookingView.From(b, today, cancellationQueue: true)).OfType<BookingView>().ToList();
    }

    // #12: cancels the booking and releases its sessions when it had been approved (Locks.ReleaseIfApprovedAsync)
    public Task ConfirmCancellationAsync(long bookingId) =>
        db.InTransactionAsync(async () =>
        {
            // The booking is locked before its status is checked, so a request cannot release its sessions twice
            var booking = await Locks.BookingAsync(db, bookingId);
            if (booking is null || booking.Status != BookingStatus.PendingCancellation)
            {
                throw new BookingStatusChangedException("p32");
            }
            booking.Status = BookingStatus.Cancelled;
            await db.SaveChangesAsync();
            await Locks.ReleaseIfApprovedAsync(db, booking);
        });

    // #13: runs every overdue booking through ExpireOverdueAsync and returns how many changed
    public async Task<int> ExpireAllOverdueAsync()
    {
        var today = Clock.Today();
        var ids = await db.Bookings.AsNoTracking()
            .Where(b => (b.Status == BookingStatus.PendingVerification || b.Status == BookingStatus.PendingCancellation)
                && b.TimeSlots.Any(s => s.Date < today))
            .OrderBy(b => b.Id)
            .Select(b => b.Id)
            .ToListAsync();

        int changed = 0;
        foreach (long id in ids)
        {
            try
            {
                if (await ExpireOverdueAsync(id))
                {
                    changed++;
                }
            }
            catch (Exception e)
            {
                // One failing booking never stops the others
                log.LogWarning(e, "Could not handle overdue booking {BookingId}", id);
                db.ChangeTracker.Clear();
            }
        }
        return changed;
    }

    // #13: one booking per transaction; running it twice changes nothing
    public Task<bool> ExpireOverdueAsync(long bookingId)
    {
        var today = Clock.Today();
        return db.InTransactionAsync(async () =>
        {
            var booking = await Locks.BookingAsync(db, bookingId);
            if (booking is null || !await db.Bookings.AnyAsync(b => b.Id == bookingId && b.TimeSlots.Any(s => s.Date < today)))
            {
                return false;
            }

            if (booking.Status == BookingStatus.PendingVerification)
            {
                booking.Status = BookingStatus.Rejected;
                booking.RejectionReason = Messages.Get("p26");
                await db.SaveChangesAsync();
                return true;
            }

            if (booking.Status == BookingStatus.PendingCancellation)
            {
                await Locks.ReleaseIfApprovedAsync(db, booking);
                booking.Status = BookingStatus.Cancelled;
                await db.SaveChangesAsync();
                return true;
            }

            return false;
        });
    }
}
