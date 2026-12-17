using FasorHub.Data;
using FasorHub.ViewModels;

namespace FasorHub.Services;

// Everything a manager decides about bookings (Lane B). Each method names the issue that fills it in.
public class BookingReviewService(AppDbContext db)
{
    private readonly AppDbContext db = db;

    // #10: pending bookings whose date has not passed, oldest first, optionally of one facility
    public Task<List<BookingView>> QueueAsync(long? facilityId) =>
        throw new NotImplementedException("Issue #10");

    // #10: occupies every session of the booking or none; locks the booking, then its sessions
    public Task ApproveAsync(long bookingId) =>
        throw new NotImplementedException("Issue #10");

    // #10: records the reason; a pending booking never held its sessions
    public Task RejectAsync(long bookingId, string reason) =>
        throw new NotImplementedException("Issue #10");

    // #12: cancellation requests whose date has not passed, in the order they were requested
    public Task<List<BookingView>> CancellationQueueAsync(long? facilityId) =>
        throw new NotImplementedException("Issue #12");

    // #12: cancels the booking and releases its sessions when it had been approved (Locks.ReleaseIfApprovedAsync)
    public Task ConfirmCancellationAsync(long bookingId) =>
        throw new NotImplementedException("Issue #12");

    // #13: runs every overdue booking through ExpireOverdueAsync and returns how many changed
    public Task<int> ExpireAllOverdueAsync() =>
        throw new NotImplementedException("Issue #13");

    // #13: one booking per transaction; running it twice changes nothing
    public Task<bool> ExpireOverdueAsync(long bookingId) =>
        throw new NotImplementedException("Issue #13");
}
