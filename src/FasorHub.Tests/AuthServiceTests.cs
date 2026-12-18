using FasorHub.Models;
using FasorHub.Services;
using FasorHub.Tests.Support;

namespace FasorHub.Tests;

public class AuthServiceTests : DbTest
{
    [Fact]
    public async Task RegisterCreatesABorrowerWithAHashedPassword()
    {
        var user = await Auth.RegisterAsync("Test User", "test@example.com", "password123", "12345678", "08123456789");

        Assert.True(user.Id > 0);
        Assert.Equal("Test User", user.Name);
        Assert.Equal(Role.Borrower, user.Role);
        Assert.NotEqual("password123", user.Password);
        Assert.True(Passwords.Verify("password123", user.Password));
    }

    [Fact]
    public async Task RegisterTrimsTheFields()
    {
        var user = await Auth.RegisterAsync("  Test User ", " trim@example.com ", "pass", " 123 ", " 081 ");

        Assert.Equal("Test User", user.Name);
        Assert.Equal("trim@example.com", user.Email);
        Assert.Equal("123", user.Identity);
        Assert.Equal("081", user.Phone);
    }

    [Fact]
    public async Task RegisterWithADuplicateEmailGivesP22()
    {
        await Auth.RegisterAsync("User 1", "duplicate@example.com", "pass1", "111", "081");

        await Invalid("p22", () => Auth.RegisterAsync("User 2", "duplicate@example.com", "pass2", "222", "082"));
    }

    [Fact]
    public async Task ADuplicateEmailIsFoundWhateverTheLetterCase()
    {
        await Auth.RegisterAsync("User 1", "case@example.com", "pass1", "111", "081");

        await Invalid("p22", () => Auth.RegisterAsync("User 2", "CASE@Example.com", "pass2", "222", "082"));
    }

    [Theory]
    [InlineData("", "a@example.com", "pass", "id", "phone")]
    [InlineData("Name", "", "pass", "id", "phone")]
    [InlineData("Name", "a@example.com", "", "id", "phone")]
    [InlineData("   ", "a@example.com", "pass", "id", "phone")]
    [InlineData("Name", "a@example.com", "pass", null, "phone")]
    [InlineData("Name", "a@example.com", "pass", "id", null)]
    public async Task RegisterWithAMissingFieldGivesP23(string? name, string? email, string? password, string? identity, string? phone)
    {
        await Invalid("p23", () => Auth.RegisterAsync(name, email, password, identity, phone));
        Assert.Equal(0, TestDb.Count("SELECT COUNT(*) FROM users"));
    }

    [Fact]
    public async Task LoginWithTheRightPasswordReturnsTheUser()
    {
        await Auth.RegisterAsync("Login Test", "login@example.com", "correctpass", "123", "081");

        var user = await Auth.LoginAsync("login@example.com", "correctpass");

        Assert.Equal("Login Test", user.Name);
        Assert.Equal(Role.Borrower, user.Role);
    }

    [Fact]
    public async Task LoginIgnoresSpacesAroundTheEmail()
    {
        await Auth.RegisterAsync("Login Test", "spaces@example.com", "correctpass", "123", "081");

        var user = await Auth.LoginAsync("  spaces@example.com ", "correctpass");

        Assert.Equal("spaces@example.com", user.Email);
    }

    [Fact]
    public async Task LoginWithAWrongPasswordGivesP21()
    {
        await Auth.RegisterAsync("Wrong Pass", "wrongpass@example.com", "correctpass", "123", "081");

        await Invalid("p21", () => Auth.LoginAsync("wrongpass@example.com", "wrongpassword"));
    }

    [Fact]
    public async Task LoginWithAnUnknownEmailGivesTheSameMessageAsAWrongPassword()
    {
        await Invalid("p21", () => Auth.LoginAsync("nobody@example.com", "anypassword"));
    }

    [Theory]
    [InlineData("", "password")]
    [InlineData("email@example.com", "")]
    [InlineData(null, "password")]
    [InlineData("email@example.com", null)]
    public async Task LoginWithEmptyCredentialsGivesP21(string? email, string? password)
    {
        await Invalid("p21", () => Auth.LoginAsync(email, password));
    }

    [Fact]
    public async Task TheSeededManagerCanSignInAsAManager()
    {
        TestDb.Fresh(seed: true);

        var user = await Auth.LoginAsync("manager@example.com", "password");

        Assert.Equal(Role.Manager, user.Role);
    }

    [Fact]
    public async Task EightRegistrationsWithOneEmailCreateOneAccount()
    {
        var outcomes = await Race(8, _ => Auth.RegisterAsync("Racer", "race@example.com", "secret", "1", "08"));

        Assert.Equal(1, outcomes.Count(o => o == "ok"));
        Assert.All(outcomes.Where(o => o != "ok"), o => Assert.Equal("p22", o));
        Assert.Equal(1, TestDb.Count("SELECT COUNT(*) FROM users WHERE email = 'race@example.com'"));
    }
}
