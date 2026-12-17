using FasorHub.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FasorHub.Controllers;

// /cancellations (issue #6)
[Authorize(Roles = Roles.Borrower)]
public class CancellationsController : AppController
{
    [HttpGet("/cancellations")]
    public IActionResult Index() => View("~/Views/Cancellations/Index.cshtml");
}
