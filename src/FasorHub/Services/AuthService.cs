using FasorHub.Data;
using FasorHub.Models;
using Microsoft.EntityFrameworkCore;

namespace FasorHub.Services;

// Registration and sign in; every new account is a borrower
public class AuthService(AppDbContext db)
{
    public async Task<User> RegisterAsync(string? name, string? email, string? password, string? identity, string? phone)
    {
        if (IsBlank(name) || IsBlank(email) || IsBlank(password) || IsBlank(identity) || IsBlank(phone))
        {
            throw new ValidationException("p23");
        }
        string cleanEmail = email!.Trim();
        if (await db.Users.AnyAsync(u => u.Email == cleanEmail))
        {
            throw new ValidationException("p22");
        }
        var user = new User
        {
            Name = name!.Trim(),
            Email = cleanEmail,
            Password = Passwords.Hash(password!),
            Role = Role.Borrower,
            Identity = identity!.Trim(),
            Phone = phone!.Trim(),
        };
        db.Users.Add(user);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException e) when (Db.IsDuplicateKey(e))
        {
            // Two registrations with the same email at the same moment are stopped by the unique index
            throw new ValidationException("p22");
        }
        return user;
    }

    public async Task<User> LoginAsync(string? email, string? password)
    {
        if (IsBlank(email) || IsBlank(password))
        {
            throw new ValidationException("p21");
        }
        string cleanEmail = email!.Trim();
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Email == cleanEmail);
        if (user is null || !Passwords.Verify(password!, user.Password))
        {
            throw new ValidationException("p21");
        }
        return user;
    }

    private static bool IsBlank(string? value) => string.IsNullOrWhiteSpace(value);
}
