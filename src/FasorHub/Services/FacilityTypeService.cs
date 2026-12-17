using FasorHub.Data;
using FasorHub.Models;
using FasorHub.ViewModels;

namespace FasorHub.Services;

// Adding, renaming, and removing facility types (issue #9)
public class FacilityTypeService(AppDbContext db)
{
    private readonly AppDbContext db = db;

    public const int MaxName = 30;

    // Every type with the number of facilities that use it, by name
    public Task<List<FacilityTypeRow>> ListAsync() =>
        throw new NotImplementedException("Issue #9");

    public Task<FacilityType?> FindAsync(long id) =>
        throw new NotImplementedException("Issue #9");

    public Task<long> CreateAsync(string? name) =>
        throw new NotImplementedException("Issue #9");

    public Task RenameAsync(long id, string? name) =>
        throw new NotImplementedException("Issue #9");

    // A type that any facility still uses cannot be removed
    public Task DeleteAsync(long id) =>
        throw new NotImplementedException("Issue #9");
}
