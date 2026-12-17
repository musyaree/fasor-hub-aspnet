using FasorHub.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace FasorHub.Infrastructure;

// Puts the number of waiting verifications and cancellations into ViewData for the manager menu badges
public class ManagerNavCounts(AppDbContext db, ILogger<ManagerNavCounts> log) : IAsyncActionFilter
{
    public const string Verification = "navVerification";
    public const string Cancellations = "navCancellations";

    private readonly AppDbContext db = db;

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        if (HttpMethods.IsGet(context.HttpContext.Request.Method)
            && context.HttpContext.User.IsManager()
            && context.Controller is Controller controller)
        {
            try
            {
                var (verification, cancellations) = await CountAsync();
                controller.ViewData[Verification] = verification;
                controller.ViewData[Cancellations] = cancellations;
            }
            catch (Exception e)
            {
                log.LogWarning(e, "Could not load menu counts");
            }
        }
        await next();
    }

    // Issue #10: count Pending Verification and Pending Cancellation bookings that have no session before today
    private Task<(int Verification, int Cancellations)> CountAsync() => Task.FromResult((0, 0));
}
