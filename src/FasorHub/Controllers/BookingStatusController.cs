using FasorHub.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FasorHub.Controllers;

// /booking-status (issue #5)
[Authorize(Roles = Roles.Borrower)]
public class BookingStatusController : AppController
{
    [HttpGet("/booking-status")]
    public IActionResult Index() => View("~/Views/BookingStatus/Index.cshtml");
}
