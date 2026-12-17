using FasorHub.Data;
using FasorHub.Infrastructure;
using FasorHub.Services;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Hosts such as Railway pass the port to listen on in PORT
if (Environment.GetEnvironmentVariable("PORT") is { Length: > 0 } port)
{
    builder.WebHost.UseUrls($"http://0.0.0.0:{port}");
}

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseMySql(Db.ConnectionString(builder.Configuration), Db.ServerVersion));

// Every page needs a signed in user unless it says [AllowAnonymous]; the role checks are on each controller
builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = "fasorhub.auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.SlidingExpiration = true;
        options.Events.OnRedirectToLogin = context =>
        {
            context.Response.Redirect("/login");
            return Task.CompletedTask;
        };
        // A page of the other role answers 403, rendered by ErrorController
        options.Events.OnRedirectToAccessDenied = context =>
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return Task.CompletedTask;
        };
    });
builder.Services.AddAuthorization(options =>
    options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

// Every POST must carry the token; the field is named _csrf so the scripts in app.js keep working
builder.Services.AddAntiforgery(options =>
{
    options.FormFieldName = "_csrf";
    options.Cookie.Name = "fasorhub.csrf";
});

// Session holds the staged changes of the Manage Schedule page; TempData holds flash messages
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.Cookie.Name = "fasorhub.session";
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
    options.IdleTimeout = TimeSpan.FromHours(2);
});

builder.Services.AddControllersWithViews(options =>
{
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
    options.Filters.Add<ManagerNavCounts>();
});

// Services are registered here once so each issue only fills in its own class
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<ScheduleService>();
builder.Services.AddScoped<BorrowerBookingService>();
builder.Services.AddScoped<BookingReviewService>();
builder.Services.AddScoped<FacilityService>();
builder.Services.AddScoped<FacilityTypeService>();
builder.Services.AddScoped<ReportService>();
builder.Services.AddScoped<ManageScheduleService>();
builder.Services.AddHostedService<ScheduledJobs>();

var app = builder.Build();

await PrepareDatabaseAsync(app);

// The hosting proxy terminates HTTPS; trust its forwarded headers whatever its address
var forwarded = new ForwardedHeadersOptions
{
    ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto,
};
forwarded.KnownIPNetworks.Clear();
forwarded.KnownProxies.Clear();
app.UseForwardedHeaders(forwarded);
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/error");
}
app.UseStatusCodePagesWithReExecute("/error/{0}");

app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = context =>
    {
        if (context.Context.Request.Path.StartsWithSegments("/fonts"))
        {
            context.Context.Response.Headers.CacheControl = "public, max-age=604800, immutable";
        }
    },
});
app.UseRouting();
app.UseSession();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();

// Creates the schema and, when SEED_ON_START=true, fills an empty database with demo data.
// The database may still be starting next to the app, so a few attempts are made before giving up.
static async Task PrepareDatabaseAsync(WebApplication app)
{
    var log = app.Services.GetRequiredService<ILogger<Program>>();
    for (int attempt = 1; ; attempt++)
    {
        try
        {
            using var scope = app.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await Db.CreateSchemaAsync(db);
            if (string.Equals(Environment.GetEnvironmentVariable("SEED_ON_START"), "true", StringComparison.OrdinalIgnoreCase)
                && await Seeder.SeedIfEmptyAsync(db))
            {
                log.LogInformation("Seeded demo data");
            }
            return;
        }
        catch (Exception e) when (attempt < 10)
        {
            log.LogWarning("Database not ready (attempt {Attempt}): {Message}", attempt, e.Message);
            await Task.Delay(TimeSpan.FromSeconds(3));
        }
    }
}
