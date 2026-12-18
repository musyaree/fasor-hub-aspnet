using FasorHub.Infrastructure;
using FasorHub.Services;
using FasorHub.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FasorHub.Controllers.Manage;

// /cancellation-requests: the queue of cancellations waiting for confirmation (issue #12)
[Authorize(Roles = Roles.Manager)]
public class CancellationRequestsController(BookingReviewService review, FacilityService facilities, ILogger<CancellationRequestsController> log) : AppController
{
    [HttpGet("/cancellation-requests")]
    public async Task<IActionResult> Index(long? booking, long? facility)
    {
        var all = (await facilities.ListAsync()).Select(row => row.Facility).ToList();
        long? facilityId = facility is > 0 && all.Any(f => f.Id == facility) ? facility : null;

        var queue = await review.CancellationQueueAsync(facilityId);
        var selected = booking is null ? null : queue.FirstOrDefault(b => b.Id == booking);
        bool filterEmpty = facilityId is not null && queue.Count == 0 && (await review.CancellationQueueAsync(null)).Count > 0;

        return View("~/Views/CancellationRequests/Index.cshtml", new CancellationRequestsPage
        {
            Queue = queue,
            Selected = selected,
            Facilities = all,
            FacilityFilter = facilityId,
            FilterEmpty = filterEmpty,
        });
    }

    [HttpPost("/cancellation-requests/confirm")]
    public async Task<IActionResult> Confirm(long? bookingId, long? facility)
    {
        if (bookingId is null)
        {
            return Redirect(UrlFor(null, facility));
        }
        try
        {
            await review.ConfirmCancellationAsync(bookingId.Value);
            FlashSuccess("p17");
            return Redirect(UrlFor(null, facility));
        }
        catch (BookingStatusChangedException e)
        {
            FlashWarning(e.MessageKey);
            return Redirect(UrlFor(null, facility));
        }
        catch (Exception e)
        {
            // Anything else leaves the request as it was, so the manager can try again
            log.LogError(e, "Could not confirm cancellation of booking {BookingId}", bookingId);
            FlashError("p18");
            return Redirect(UrlFor(bookingId, facility));
        }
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
        return query.Count == 0 ? "/cancellation-requests" : "/cancellation-requests?" + string.Join("&", query);
    }
}
