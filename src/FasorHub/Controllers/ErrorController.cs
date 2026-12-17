using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FasorHub.Controllers;

// Renders 403, 404, and other error codes as a page instead of an empty response
[AllowAnonymous]
[IgnoreAntiforgeryToken]
public class ErrorController : AppController
{
    [Route("/error/{code:int}")]
    public IActionResult Status(int code)
    {
        Response.StatusCode = code;
        return View("Error", code);
    }

    [Route("/error")]
    public IActionResult Unhandled()
    {
        Response.StatusCode = 500;
        return View("Error", 500);
    }
}
