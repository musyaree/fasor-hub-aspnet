using FasorHub.Infrastructure;
using FasorHub.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FasorHub.Controllers;

// /cancellations (issue #6)
[Authorize(Roles = Roles.Borrower)]
public class CancellationsController(BorrowerBookingService bookingService) : AppController
{
    [HttpGet("/cancellations")]
    public async Task<IActionResult> Index(long? booking)
    {
        var bookings = await bookingService.CancellableForAsync(CurrentUserId);

        ViewData["Bookings"] = bookings;
        ViewData["NoBookings"] = bookings.Count == 0;

        // Select booking by id if provided
        if (bookings.Count > 0 && booking is not null)
        {
            var selectedBooking = bookings.FirstOrDefault(b => b.Id == booking);
            ViewData["Selected"] = selectedBooking;
        }

        return View();
    }

    [HttpPost("/cancellations")]
    public async Task<IActionResult> RequestCancellation(long booking, string? reason)
    {
        try
        {
            await bookingService.RequestCancellationAsync(CurrentUserId, booking, reason);
            FlashSuccess("p06");
            return Redirect("/cancellations");
        }
        catch (ValidationException e)
        {
            FlashError(e.Message);
            return Redirect($"/cancellations?booking={booking}");
        }
    }
}
