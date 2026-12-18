using FasorHub.Services;
using FasorHub.Tests.Support;

namespace FasorHub.Tests;

public class FacilityTypeTests : DbTest
{
    [Fact]
    public async Task CreatingAddsATypeWithATrimmedAndSingleSpacedName()
    {
        long id = await Types.CreateAsync("   Table    tennis  ");

        Assert.Equal("Table tennis", (await Types.FindAsync(id))!.Name);
    }

    [Theory]
    [InlineData("Futsal")]
    [InlineData("Table-Tennis 2")]
    [InlineData("A")]
    public async Task ValidNamesAreAccepted(string name)
    {
        long id = await Types.CreateAsync(name);

        Assert.Equal(name, (await Types.FindAsync(id))!.Name);
    }

    [Fact]
    public async Task ANameOfExactly30CharactersIsAccepted()
    {
        await Types.CreateAsync(new string('a', 30));

        Assert.Equal(1, TestDb.Count("SELECT COUNT(*) FROM facility_types"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("    ")]
    [InlineData(null)]
    [InlineData("Futsal!")]
    [InlineData("Soccer_field")]
    [InlineData("<b>Bold</b>")]
    [InlineData("123456789012345678901234567890X")]
    public async Task InvalidNamesGiveP41AndNothingIsSaved(string? name)
    {
        await Invalid("p41", () => Types.CreateAsync(name));

        Assert.Equal(0, TestDb.Count("SELECT COUNT(*) FROM facility_types"));
    }

    [Theory]
    [InlineData("futsal")]
    [InlineData("FUTSAL")]
    [InlineData("  Futsal  ")]
    public async Task ADuplicateIgnoringCaseAndSpacingGivesP42(string name)
    {
        await Types.CreateAsync("Futsal");

        await Invalid("p42", () => Types.CreateAsync(name));
        Assert.Equal(1, TestDb.Count("SELECT COUNT(*) FROM facility_types"));
    }

    [Fact]
    public async Task ASingleSpaceAndARunOfSpacesAreTheSameName()
    {
        await Types.CreateAsync("Table tennis");

        await Invalid("p42", () => Types.CreateAsync("Table     tennis"));
    }

    [Fact]
    public async Task RenamingChangesTheNameOfFacilitiesThatUseTheType()
    {
        long type = AddType("Futsal");
        long facility = AddFacility("Court", "Futsal");

        await Types.RenameAsync(type, "Indoor futsal");

        Assert.Equal("Indoor futsal", (await new FacilityService(Db(), Schedule).FindAsync(facility))!.Type.Name);
    }

    [Fact]
    public async Task ATypeCanBeRenamedToADifferentCaseOfItself()
    {
        long type = AddType("futsal");

        await Types.RenameAsync(type, "Futsal");

        Assert.Equal("Futsal", (await Types.FindAsync(type))!.Name);
    }

    [Fact]
    public async Task RenamingToAnotherTypesNameGivesP42()
    {
        AddType("Futsal");
        long tennis = AddType("Tennis");

        await Invalid("p42", () => Types.RenameAsync(tennis, "FUTSAL"));
        Assert.Equal("Tennis", (await Types.FindAsync(tennis))!.Name);
    }

    [Fact]
    public async Task RenamingWithAnInvalidNameGivesP41()
    {
        long type = AddType("Futsal");

        await Invalid("p41", () => Types.RenameAsync(type, "Bad name!"));
    }

    [Fact]
    public async Task RenamingATypeThatNoLongerExistsGivesP01()
    {
        await Invalid("p01", () => Types.RenameAsync(99999999, "Anything"));
    }

    [Fact]
    public async Task ATypeUsedByAFacilityCannotBeRemoved()
    {
        AddFacility("Court", "Futsal");
        long type = (await Types.ListAsync()).Single().Type.Id;

        await Invalid("p43", () => Types.DeleteAsync(type));
        Assert.NotNull(await Types.FindAsync(type));
    }

    [Fact]
    public async Task AnUnusedTypeCanBeRemovedAndIsThenGone()
    {
        long type = AddType("Squash");

        await Types.DeleteAsync(type);

        Assert.Null(await Types.FindAsync(type));
        Assert.Empty(await Types.ListAsync());
    }

    [Fact]
    public async Task ATypeBecomesRemovableOnceItsLastFacilityIsGone()
    {
        long facility = AddFacility("Court", "Futsal");
        long type = (await Types.ListAsync()).Single().Type.Id;
        await Invalid("p43", () => Types.DeleteAsync(type));

        await Facilities.DeleteAsync(facility);
        await Types.DeleteAsync(type);

        Assert.Null(await Types.FindAsync(type));
    }

    [Fact]
    public async Task RemovingATypeThatNoLongerExistsGivesP01()
    {
        await Invalid("p01", () => Types.DeleteAsync(99999999));
    }

    [Fact]
    public async Task TheListShowsHowManyFacilitiesUseEachType()
    {
        AddFacility("One", "Futsal");
        AddFacility("Two", "Futsal");
        AddType("Tennis");

        var rows = await Types.ListAsync();

        Assert.Equal([("Futsal", 2), ("Tennis", 0)], rows.OrderBy(r => r.Type.Name).Select(r => (r.Type.Name, r.Facilities)));
    }

    [Fact]
    public async Task TheSameNameAddedByEightManagersAtOnceIsSavedOnce()
    {
        var outcomes = await Race(8, _ => Types.CreateAsync("Padel"));

        Assert.Equal(1, outcomes.Count(o => o == "ok"));
        Assert.All(outcomes.Where(o => o != "ok"), o => Assert.Equal("p42", o));
        Assert.Equal(1, TestDb.Count("SELECT COUNT(*) FROM facility_types"));
    }

    [Fact]
    public async Task AFacilityBeingAddedKeepsItsTypeFromBeingRemoved()
    {
        long type = AddType("Futsal");

        var outcomes = await Race(2, i => i == 0
            ? Types.DeleteAsync(type)
            : Facilities.CreateAsync("Court", type, null));

        // Exactly one of the two wins; a facility is never left pointing at a removed type
        Assert.Equal(1, outcomes.Count(o => o == "ok"));
        Assert.Equal(TestDb.Count("SELECT COUNT(*) FROM facilities"), TestDb.Count("SELECT COUNT(*) FROM facility_types"));
    }
}
