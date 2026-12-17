using System.Security.Claims;
using FasorHub.Models;

namespace FasorHub.Infrastructure;

// Reads the signed in user from the authentication cookie; the claims are written by AccountController
public static class UserClaims
{
    public const string Phone = "phone";
    public const string Identity = "identity";

    public static ClaimsPrincipal Create(User user) =>
        new(new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new Claim(ClaimTypes.Name, user.Name),
                new Claim(ClaimTypes.Email, user.Email),
                new Claim(ClaimTypes.Role, user.Role.ToString()),
                new Claim(Phone, user.Phone ?? ""),
                new Claim(Identity, user.Identity ?? ""),
            ],
            "Cookies"));

    public static long UserId(this ClaimsPrincipal principal) =>
        long.Parse(principal.FindFirstValue(ClaimTypes.NameIdentifier) ?? throw new InvalidOperationException("Not signed in"));

    public static bool IsManager(this ClaimsPrincipal principal) => principal.IsInRole(nameof(Role.Manager));

    public static string DisplayName(this ClaimsPrincipal principal) => principal.FindFirstValue(ClaimTypes.Name) ?? "";

    public static string PhoneNumber(this ClaimsPrincipal principal) => principal.FindFirstValue(Phone) ?? "";
}

// Role names for [Authorize(Roles = ...)]
public static class Roles
{
    public const string Borrower = nameof(Role.Borrower);
    public const string Manager = nameof(Role.Manager);
}
