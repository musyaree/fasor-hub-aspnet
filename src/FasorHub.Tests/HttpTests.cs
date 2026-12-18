using System.Net;
using System.Text.RegularExpressions;
using FasorHub.Services;
using FasorHub.Tests.Support;
using Microsoft.AspNetCore.Mvc.Testing;

namespace FasorHub.Tests;

// The whole app in memory: login, roles, anti-forgery tokens, and the pages a visitor can reach
public partial class HttpTests : DbTest
{
    private readonly WebApplicationFactory<Program> factory;

    public HttpTests() : base(seed: true)
    {
        factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
            b.UseSetting("ConnectionStrings:Default", TestDb.ConnectionString));
    }

    public override void Dispose()
    {
        factory.Dispose();
        base.Dispose();
    }

    private HttpClient NewClient() =>
        factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });

    [GeneratedRegex("""name="_csrf"[^>]*value="([^"]+)"|value="([^"]+)"[^>]*name="_csrf" """)]
    private static partial Regex Csrf();

    private static async Task<string> TokenFrom(HttpClient client, string path)
    {
        string html = await client.GetStringAsync(path);
        var match = Csrf().Match(html);
        Assert.True(match.Success, "No anti-forgery token on " + path);
        return match.Groups[1].Success ? match.Groups[1].Value : match.Groups[2].Value;
    }

    private static Task<HttpResponseMessage> Post(HttpClient client, string path, string token, params (string Key, string Value)[] fields)
    {
        var form = fields.Select(f => new KeyValuePair<string, string>(f.Key, f.Value)).ToList();
        form.Add(new("_csrf", token));
        return client.PostAsync(path, new FormUrlEncodedContent(form));
    }

    private async Task<HttpClient> SignedIn(string email, string password = "password")
    {
        var client = NewClient();
        string token = await TokenFrom(client, "/login");
        var response = await Post(client, "/login", token, ("email", email), ("password", password));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return client;
    }

    // ---- who can reach what ----

    [Theory]
    [InlineData("/schedule")]
    [InlineData("/booking-status")]
    [InlineData("/cancellations")]
    [InlineData("/history")]
    [InlineData("/manage-schedule")]
    [InlineData("/verification")]
    [InlineData("/reports")]
    [InlineData("/manage-facilities")]
    public async Task ProtectedPagesSendAVisitorToTheLoginPage(string path)
    {
        var response = await NewClient().GetAsync(path);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/login", response.Headers.Location!.OriginalString);
    }

    [Theory]
    [InlineData("/login")]
    [InlineData("/register")]
    [InlineData("/css/app.css")]
    [InlineData("/js/app.js")]
    public async Task PublicPagesAndStaticFilesAreOpen(string path)
    {
        Assert.Equal(HttpStatusCode.OK, (await NewClient().GetAsync(path)).StatusCode);
    }

    [Theory]
    [InlineData("/manage-schedule")]
    [InlineData("/verification")]
    [InlineData("/cancellation-requests")]
    [InlineData("/manage-facilities")]
    [InlineData("/reports")]
    public async Task ABorrowerCannotOpenManagerPages(string path)
    {
        var client = await SignedIn("alice@example.com");

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(path)).StatusCode);
    }

    [Theory]
    [InlineData("/schedule")]
    [InlineData("/booking-status")]
    [InlineData("/cancellations")]
    public async Task AManagerCannotOpenBorrowerPages(string path)
    {
        var client = await SignedIn("manager@example.com");

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(path)).StatusCode);
    }

    [Theory]
    [InlineData("alice@example.com", "/schedule")]
    [InlineData("manager@example.com", "/manage-schedule")]
    public async Task SigningInLandsOnTheFirstPageOfTheRole(string email, string landing)
    {
        var client = NewClient();
        string token = await TokenFrom(client, "/login");

        var response = await Post(client, "/login", token, ("email", email), ("password", "password"));

        Assert.Equal(landing, response.Headers.Location!.OriginalString);
    }

    [Theory]
    [InlineData("/schedule", "alice@example.com")]
    [InlineData("/booking-status", "alice@example.com")]
    [InlineData("/cancellations", "alice@example.com")]
    [InlineData("/history", "alice@example.com")]
    [InlineData("/history", "manager@example.com")]
    [InlineData("/manage-schedule", "manager@example.com")]
    [InlineData("/verification", "manager@example.com")]
    [InlineData("/cancellation-requests", "manager@example.com")]
    [InlineData("/manage-facilities", "manager@example.com")]
    [InlineData("/reports", "manager@example.com")]
    public async Task EachPageOpensForItsRole(string path, string email)
    {
        var client = await SignedIn(email);

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(path)).StatusCode);
    }

    // ---- anti-forgery ----

    [Fact]
    public async Task APostWithoutATokenIsRejected()
    {
        var client = NewClient();
        await client.GetAsync("/login");

        var response = await client.PostAsync("/login", new FormUrlEncodedContent([new("email", "alice@example.com"), new("password", "password")]));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task APostWithAWrongTokenIsRejected()
    {
        var client = NewClient();
        await client.GetAsync("/login");

        var response = await Post(client, "/login", "not-a-real-token", ("email", "alice@example.com"), ("password", "password"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task ASignedInPostWithoutATokenIsRejectedOnAManagerPage()
    {
        var client = await SignedIn("manager@example.com");

        var response = await client.PostAsync("/verification/approve", new FormUrlEncodedContent([new("bookingId", "1")]));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ---- accounts ----

    [Fact]
    public async Task AWrongPasswordShowsP21AndDoesNotSignIn()
    {
        var client = NewClient();
        string token = await TokenFrom(client, "/login");

        var response = await Post(client, "/login", token, ("email", "alice@example.com"), ("password", "wrong"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(Messages.Get("p21"), await response.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.Redirect, (await client.GetAsync("/schedule")).StatusCode);
    }

    [Fact]
    public async Task RegisteringThenSigningInThenSigningOutWorks()
    {
        var client = NewClient();
        string token = await TokenFrom(client, "/register");

        var registered = await Post(client, "/register", token,
            ("name", "New Person"), ("email", "new@example.com"), ("password", "secret123"), ("identity", "5025251999"), ("phone", "0812"));
        Assert.Equal(HttpStatusCode.Redirect, registered.StatusCode);
        Assert.Equal("/login", registered.Headers.Location!.OriginalString);

        var signedIn = await SignedIn("new@example.com", "secret123");
        Assert.Equal(HttpStatusCode.OK, (await signedIn.GetAsync("/schedule")).StatusCode);

        string logoutToken = await TokenFrom(signedIn, "/schedule");
        var loggedOut = await Post(signedIn, "/logout", logoutToken);
        Assert.Equal("/login", loggedOut.Headers.Location!.OriginalString);
        Assert.Equal(HttpStatusCode.Redirect, (await signedIn.GetAsync("/schedule")).StatusCode);
    }

    [Fact]
    public async Task RegisteringWithAnEmailInUseShowsP22()
    {
        var client = NewClient();
        string token = await TokenFrom(client, "/register");

        var response = await Post(client, "/register", token,
            ("name", "Another Alice"), ("email", "alice@example.com"), ("password", "x"), ("identity", "1"), ("phone", "1"));

        string html = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.OK, html[..Math.Min(1500, html.Length)]);
        Assert.Contains(Messages.Get("p22"), html);
    }

    [Fact]
    public async Task RegisteringWithAMissingFieldShowsP23()
    {
        var client = NewClient();
        string token = await TokenFrom(client, "/register");

        var response = await Post(client, "/register", token,
            ("name", ""), ("email", "x@example.com"), ("password", "x"), ("identity", "1"), ("phone", "1"));

        string html = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.OK, html[..Math.Min(1500, html.Length)]);
        Assert.Contains(Messages.Get("p23"), html);
        Assert.Equal(0, TestDb.Count("SELECT COUNT(*) FROM users WHERE email = 'x@example.com'"));
    }

    [Fact]
    public async Task ASignedInUserOpeningLoginIsSentHome()
    {
        var client = await SignedIn("alice@example.com");

        var response = await client.GetAsync("/login");

        Assert.Equal("/schedule", response.Headers.Location!.OriginalString);
    }

    // ---- reports ----

    [Fact]
    public async Task AReportWithTheStartAfterTheEndShowsP19()
    {
        var client = await SignedIn("manager@example.com");

        string html = await client.GetStringAsync("/reports?run=true&startDate=2031-02-01&endDate=2031-01-01");

        Assert.Contains(Messages.Get("p19"), html);
    }

    [Fact]
    public async Task AReportOfAPeriodWithoutBookingsShowsP20()
    {
        var client = await SignedIn("manager@example.com");

        string html = await client.GetStringAsync("/reports?run=true&startDate=2031-01-01&endDate=2031-01-31");

        Assert.Contains(Messages.Get("p20"), html);
    }

    [Fact]
    public async Task AReportOfTheSeededPeriodListsBookings()
    {
        var client = await SignedIn("manager@example.com");
        var from = Today.AddDays(-20);
        var to = Today.AddDays(20);

        string html = await client.GetStringAsync($"/reports?run=true&startDate={from:yyyy-MM-dd}&endDate={to:yyyy-MM-dd}");

        Assert.DoesNotContain(Messages.Get("p20"), html);
        Assert.Contains("Lapangan Futsal A", html);
    }

    // ---- a manager decision through the page ----

    [Fact]
    public async Task AManagerApprovingThroughThePageOccupiesTheSessionsAndShowsP12()
    {
        long pending = TestDb.Count("SELECT id FROM bookings WHERE status = '1' AND id NOT IN (SELECT booking_id FROM booking_time_slot WHERE time_slot_id IN (SELECT time_slot_id FROM booking_time_slot GROUP BY time_slot_id HAVING COUNT(*) > 1)) AND NOT EXISTS (SELECT 1 FROM booking_time_slot bts JOIN time_slots ts ON ts.id = bts.time_slot_id WHERE bts.booking_id = bookings.id AND ts.`date` < CURDATE()) ORDER BY id LIMIT 1");
        var client = await SignedIn("manager@example.com");
        string token = await TokenFrom(client, "/manage-schedule");

        var response = await Post(client, "/verification/approve", token, ("bookingId", pending.ToString()));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(BookingStatusCode.Approved, TestDb.Count("SELECT status FROM bookings WHERE id = {0}", pending));
        string html = await client.GetStringAsync("/verification");
        Assert.Contains(Messages.Get("p12"), html);
    }

    private static class BookingStatusCode
    {
        public const long Approved = 2;
    }
}
