using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FasorHub.Controllers;

// The root sends each person to the first page of their role
[AllowAnonymous]
public class HomeController : AppController
{
    [HttpGet("/")]
    public IActionResult Index() => User.Identity?.IsAuthenticated == true ? RedirectHome() : Redirect("/login");
}
