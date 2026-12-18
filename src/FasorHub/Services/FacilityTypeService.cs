using System.Text.RegularExpressions;
using FasorHub.Data;
using FasorHub.Models;
using FasorHub.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace FasorHub.Services;

// Adding, renaming, and removing facility types (issue #9)
public partial class FacilityTypeService(AppDbContext db)
{
    private readonly AppDbContext db = db;

    public const int MaxName = 30;

    // Every type with the number of facilities that use it, by name
    public Task<List<FacilityTypeRow>> ListAsync() =>
        db.FacilityTypes.AsNoTracking()
            .OrderBy(t => t.Name)
            .Select(t => new FacilityTypeRow(t, t.Facilities.Count))
            .ToListAsync();

    public Task<FacilityType?> FindAsync(long id) =>
        db.FacilityTypes.AsNoTracking().FirstOrDefaultAsync(t => t.Id == id);

    public async Task<long> CreateAsync(string? name)
    {
        string clean = Validate(name);
        try
        {
            return await db.InTransactionAsync(async () =>
            {
                if (await NameTakenAsync(clean, 0))
                {
                    throw new ValidationException("p42");
                }
                var type = new FacilityType { Name = clean };
                db.FacilityTypes.Add(type);
                await db.SaveChangesAsync();
                return type.Id;
            });
        }
        catch (DbUpdateException e) when (Db.IsDuplicateKey(e))
        {
            // Two requests adding the same name at once are stopped by the unique index
            throw new ValidationException("p42");
        }
    }

    public async Task RenameAsync(long id, string? name)
    {
        string clean = Validate(name);
        try
        {
            await db.InTransactionAsync(async () =>
            {
                var type = await Locks.TypeAsync(db, id) ?? throw new ValidationException("p01");
                if (await NameTakenAsync(clean, id))
                {
                    throw new ValidationException("p42");
                }
                type.Name = clean;
                await db.SaveChangesAsync();
            });
        }
        catch (DbUpdateException e) when (Db.IsDuplicateKey(e))
        {
            throw new ValidationException("p42");
        }
    }

    // A type that any facility still uses cannot be removed
    public Task DeleteAsync(long id) =>
        db.InTransactionAsync(async () =>
        {
            var type = await Locks.TypeAsync(db, id) ?? throw new ValidationException("p01");
            if (await db.Facilities.AnyAsync(f => f.TypeId == id))
            {
                throw new ValidationException("p43");
            }
            db.FacilityTypes.Remove(type);
            await db.SaveChangesAsync();
        });

    // Trims the name and turns any run of spaces into one space, so two spellings cannot differ only by spacing
    public static string Clean(string? name) => name is null ? "" : Spaces().Replace(name.Trim(), " ");

    // The column collation ignores case, so this also finds the same name written differently
    private Task<bool> NameTakenAsync(string name, long exceptId) =>
        db.FacilityTypes.AnyAsync(t => t.Name == name && t.Id != exceptId);

    private static string Validate(string? name)
    {
        string clean = Clean(name);
        if (clean.Length == 0 || clean.Length > MaxName || !Allowed().IsMatch(clean))
        {
            throw new ValidationException("p41");
        }
        return clean;
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    [GeneratedRegex(@"^[\p{L}\p{N}][\p{L}\p{N} -]*$")]
    private static partial Regex Allowed();
}
