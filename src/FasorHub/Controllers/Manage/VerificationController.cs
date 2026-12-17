using FasorHub.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FasorHub.Controllers.Manage;

// /verification (issue #10)
[Authorize(Roles = Roles.Manager)]
public class VerificationController : AppController
{
    [HttpGet("/verification")]
    public IActionResult Index() => View("~/Views/Verification/Index.cshtml");
}
