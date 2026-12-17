using FasorHub.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FasorHub.Controllers;

// /schedule (issue #3 and #4)
[Authorize(Roles = Roles.Borrower)]
public class ScheduleController : AppController
{
    [HttpGet("/schedule")]
    public IActionResult Index() => View("~/Views/Schedule/Index.cshtml");
}
