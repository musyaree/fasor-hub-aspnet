using FasorHub.Infrastructure;
using FasorHub.Services;
using Microsoft.AspNetCore.Mvc;

namespace FasorHub.Controllers;

// Shared helpers for every page: flash messages from the catalog and the signed in user's home page
public abstract class AppController : Controller
{
    public const string FlashSuccessKey = "flash_success";
    public const string FlashErrorKey = "flash_error";
    public const string FlashWarningKey = "flash_warning";

    // Each takes a catalog key such as "p02", never literal text
    protected void FlashSuccess(string messageKey) => TempData[FlashSuccessKey] = Messages.Get(messageKey);

    protected void FlashError(string messageKey) => TempData[FlashErrorKey] = Messages.Get(messageKey);

    protected void FlashWarning(string messageKey) => TempData[FlashWarningKey] = Messages.Get(messageKey);

    protected long CurrentUserId => User.UserId();

    protected IActionResult RedirectHome() => Redirect(User.IsManager() ? "/manage-schedule" : "/schedule");
}
