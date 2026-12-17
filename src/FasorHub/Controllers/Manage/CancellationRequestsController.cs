using FasorHub.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FasorHub.Controllers.Manage;

// /cancellation-requests (issue #12)
[Authorize(Roles = Roles.Manager)]
public class CancellationRequestsController : AppController
{
    [HttpGet("/cancellation-requests")]
    public IActionResult Index() => View("~/Views/CancellationRequests/Index.cshtml");
}
