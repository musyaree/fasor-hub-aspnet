using FasorHub.Data;
using FasorHub.Models;
using FasorHub.ViewModels;

namespace FasorHub.Services;

// Everything a borrower does with bookings (Lane A). Each method names the issue that fills it in.
public class BorrowerBookingService(AppDbContext db)
{
    private readonly AppDbContext db = db;

    // #4: one to four sessions of one facility on one date; locks the sessions by id, then saves in one transaction
    public Task<long> SubmitAsync(long userId, string? unit, int participants, string? contact, string? purpose,
        IReadOnlyCollection<long> slotIds) =>
        throw new NotImplementedException("Issue #4");

    // #5: the user's bookings dated today or later, newest first
    public Task<List<BookingView>> UpcomingForAsync(long userId) =>
        throw new NotImplementedException("Issue #5");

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
