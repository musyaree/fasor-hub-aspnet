using FasorHub.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FasorHub.Controllers.Manage;

// /manage-facilities (issue #9)
[Authorize(Roles = Roles.Manager)]
public class FacilitiesController : AppController
{
    [HttpGet("/manage-facilities")]
    public IActionResult Index() => View("~/Views/Facilities/Index.cshtml");
}
