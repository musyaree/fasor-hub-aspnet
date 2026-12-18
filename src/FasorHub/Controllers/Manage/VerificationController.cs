using FasorHub.Infrastructure;
using FasorHub.Services;
using FasorHub.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FasorHub.Controllers.Manage;

// /verification: the queue of bookings waiting for a decision (issue #10)
[Authorize(Roles = Roles.Manager)]
public class VerificationController(BookingReviewService review, FacilityService facilities) : AppController
{
    [HttpGet("/verification")]
    public Task<IActionResult> Index(long? booking, string? reject, long? facility, string? reason) =>
        ShowAsync(booking, reason, reject == "1", null, facility);

    [HttpPost("/verification/approve")]
    public async Task<IActionResult> Approve(long? bookingId, long? facility)
    {
        if (bookingId is null)
        {
            return Redirect(UrlFor(null, facility));
        }
        try
        {
            await review.ApproveAsync(bookingId.Value);
            FlashSuccess("p12");
            return Redirect(UrlFor(null, facility));
        }
        catch (SlotUnavailableException e)
        {
            FlashWarning(e.MessageKey);
            return Redirect(UrlFor(bookingId, facility));
        }
        catch (BookingStatusChangedException e)
        {
            FlashWarning(e.MessageKey);
            return Redirect(UrlFor(null, facility));
        }
    }

    [HttpPost("/verification/reject")]
    public async Task<IActionResult> Reject(long? bookingId, long? facility, string? reason)
    {
        if (bookingId is null)
        {
            return Redirect(UrlFor(null, facility));
        }
        try
        {
            await review.RejectAsync(bookingId.Value, reason);
            FlashError("p13");
            return Redirect(UrlFor(null, facility));
        }
        catch (ValidationException e)
        {
            // The reason is required: show the same page with the dialog open and the message on the field
            return await ShowAsync(bookingId, null, true, e.Message, facility);
        }
        catch (BookingStatusChangedException e)
        {
            FlashWarning(e.MessageKey);
            return Redirect(UrlFor(null, facility));
        }
    }

    private async Task<IActionResult> ShowAsync(long? selectedId, string? reason, bool rejectOpen, string? reasonError, long? requestedFacility)
    {
        var all = (await facilities.ListAsync()).Select(row => row.Facility).ToList();
        long? facilityId = requestedFacility is > 0 && all.Any(f => f.Id == requestedFacility) ? requestedFacility : null;

        var queue = await review.QueueAsync(facilityId);
        var selected = selectedId is null ? null : queue.FirstOrDefault(b => b.Id == selectedId);
        bool filterEmpty = facilityId is not null && queue.Count == 0 && (await review.QueueAsync(null)).Count > 0;

        return View("~/Views/Verification/Index.cshtml", new VerificationPage
        {
            Queue = queue,
            Selected = selected,
            Facilities = all,
            FacilityFilter = facilityId,
            FilterEmpty = filterEmpty,
            RejectOpen = rejectOpen && selected is not null,
            ReasonError = reasonError,
            Reason = reason,
        });
    }

    // Keeps the facility filter when going back to the page
    private static string UrlFor(long? bookingId, long? facility)
    {
        var query = new List<string>();
        if (bookingId is not null)
        {
            query.Add("booking=" + bookingId);
        }
        if (facility is > 0)
        {
            query.Add("facility=" + facility);
        }
        return query.Count == 0 ? "/verification" : "/verification?" + string.Join("&", query);
    }
}
