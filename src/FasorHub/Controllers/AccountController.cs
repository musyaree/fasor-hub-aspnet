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

    [HttpGet("/register")]
    public IActionResult Register() => User.Identity?.IsAuthenticated == true ? RedirectHome() : View();

    [HttpPost("/register")]
    public async Task<IActionResult> Register(string? name, string? email, string? password, string? identity, string? phone)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectHome();
        }
        try
        {
            await auth.RegisterAsync(name, email, password, identity, phone);
            FlashSuccess("p24");
            return Redirect("/login");
        }
        catch (ValidationException e)
        {
            ViewData["Error"] = e.MessageKey; // The view looks the text up by key
            ViewData["ErrorKey"] = e.MessageKey; // For aria-invalid on email field when p22
            ViewData["Name"] = name?.Trim();
            ViewData["Email"] = email?.Trim();
            ViewData["Identity"] = identity?.Trim();
            ViewData["Phone"] = phone?.Trim();
            // Password is not echoed back
            return View();
        }
    }
}
