using FasorHub.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FasorHub.Controllers.Manage;

// /reports (issue #8)
[Authorize(Roles = Roles.Manager)]
public class ReportsController : AppController
{
    [HttpGet("/reports")]
    public IActionResult Index() => View("~/Views/Reports/Index.cshtml");
}
