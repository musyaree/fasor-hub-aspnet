using FasorHub.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FasorHub.Controllers.Manage;

// /manage-schedule (issue #11)
[Authorize(Roles = Roles.Manager)]
public class ManageScheduleController : AppController
{
    [HttpGet("/manage-schedule")]
    public IActionResult Index() => View("~/Views/ManageSchedule/Index.cshtml");
}
