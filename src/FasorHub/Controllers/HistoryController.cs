using FasorHub.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FasorHub.Controllers;

// /history (issue #7)
[Authorize]
public class HistoryController : AppController
{
    [HttpGet("/history")]
    public IActionResult Index() => View("~/Views/History/Index.cshtml");
}
