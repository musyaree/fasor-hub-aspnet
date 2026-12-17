using FasorHub.Infrastructure;
using FasorHub.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FasorHub.Controllers;

// Sign in, sign out, and registration
[AllowAnonymous]
public class AccountController(AuthService auth) : AppController
{
    [HttpGet("/login")]
    public IActionResult Login() => User.Identity?.IsAuthenticated == true ? RedirectHome() : View();

    [HttpPost("/login")]
    public async Task<IActionResult> Login(string? email, string? password)
    {
        try
        {
            var user = await auth.LoginAsync(email, password);
            HttpContext.Session.Clear();
            var principal = UserClaims.Create(user);
            await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal);
            HttpContext.User = principal;
            return RedirectHome();
        }
        catch (ValidationException e)
        {
            ViewData["Error"] = e.Message;
            ViewData["Email"] = email?.Trim();
            return View();
        }
    }

    [HttpPost("/logout")]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        HttpContext.Session.Clear();
        return Redirect("/login");
    }

    [HttpGet("/logout")]
    public IActionResult LogoutPage() => Redirect("/login");

    // Issue #2: POST /register that calls AuthService.RegisterAsync, flashes P24, and goes to /login
    [HttpGet("/register")]
    public IActionResult Register() => User.Identity?.IsAuthenticated == true ? RedirectHome() : View();
}
