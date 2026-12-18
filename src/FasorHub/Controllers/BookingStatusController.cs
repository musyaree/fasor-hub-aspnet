using FasorHub.Infrastructure;
using FasorHub.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FasorHub.Controllers;

// /booking-status (issue #5)
[Authorize(Roles = Roles.Borrower)]
public class BookingStatusController(BorrowerBookingService booking) : AppController
{
    [HttpGet("/booking-status")]
    public async Task<IActionResult> Index(long? selected)
    {
        var bookings = await booking.UpcomingForAsync(CurrentUserId);

        ViewData["Bookings"] = bookings;
        ViewData["NoBookings"] = bookings.Count == 0;

        // Select booking by id, or default to first
        if (bookings.Count > 0)
        {
            var selectedBooking = bookings.FirstOrDefault(b => b.Id == selected) ?? bookings[0];
            ViewData["Selected"] = selectedBooking;
        }

        return View();
    }
}
