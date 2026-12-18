using FasorHub.Models;
using FasorHub.Services;
using FasorHub.Tests.Support;
using FasorHub.ViewModels;

namespace FasorHub.Tests;

public class ScheduleServiceTests : DbTest
{
    private async Task<Cell> CellOf(long facility, DateOnly date)
    {
        var grid = await Schedule.MonthGridAsync(facility, date.Year, date.Month);
        return grid.Cells.Single(c => c.Date == date);
    }

    [Fact]
    public async Task ADayWithAllSessionsAvailableIsAvailable()
    {
        long facility = AddFacility(days: 5);

        Assert.Equal(DateStatus.Available, (await CellOf(facility, Today.AddDays(2))).Status);
    }

    [Fact]
    public async Task ADayWithSomeSessionsTakenIsPartial()
    {
        long facility = AddFacility(days: 5);
        SetSlots(Slots(facility, 2).Take(1), SlotStatus.Occupied);

        Assert.Equal(DateStatus.Partial, (await CellOf(facility, Today.AddDays(2))).Status);
    }

    [Fact]
    public async Task ADayWithOnlyClosedSessionsIsClosed()
    {
        long facility = AddFacility(days: 5);
        SetSlots(Slots(facility, 2), SlotStatus.Closed);

        Assert.Equal(DateStatus.Closed, (await CellOf(facility, Today.AddDays(2))).Status);
    }

    [Fact]
    public async Task ADayWithNothingLeftToBookIsFull()
    {
        long facility = AddFacility(days: 5);
        var slots = Slots(facility, 2);
        SetSlots(slots.Take(3), SlotStatus.Occupied);
        SetSlots(slots.Skip(3), SlotStatus.Closed);

        Assert.Equal(DateStatus.Full, (await CellOf(facility, Today.AddDays(2))).Status);
    }

    [Fact]
    public async Task ADayBeforeTodayIsPastAndCannotBeSelected()
    {
        long facility = AddFacility(days: 5, startOffset: -2);

        var cell = await CellOf(facility, Today.AddDays(-1));

        Assert.Equal(DateStatus.Past, cell.Status);
        Assert.False(cell.IsSelectable);
    }

    [Fact]
    public async Task ADayWithoutSessionsIsEmptyAndCannotBeSelected()
    {
        long facility = AddFacility(days: 2);

        var cell = await CellOf(facility, Today.AddDays(20));

        Assert.Equal(DateStatus.Empty, cell.Status);
        Assert.False(cell.IsSelectable);
    }

    [Fact]
    public async Task TodayIsMarked()
    {
        long facility = AddFacility(days: 2);
        var grid = await Schedule.MonthGridAsync(facility, Today.Year, Today.Month);

        Assert.Equal([Today], grid.Cells.Where(c => c.Today).Select(c => c.Date!.Value));
    }

    [Fact]
    public async Task SessionsOfADayAreFourAndEarliestFirst()
    {
        long facility = AddFacility(days: 3);

        var slots = await Schedule.SlotsOnAsync(facility, Today.AddDays(1));

        Assert.Equal(["08:00-10:00", "10:00-12:00", "13:00-15:00", "15:00-17:00"], slots.Select(s => s.Range));
    }

    [Fact]
    public async Task SessionsOfADayWithoutSessionsAreEmpty()
    {
        long facility = AddFacility(days: 1);

        Assert.Empty(await Schedule.SlotsOnAsync(facility, Today.AddDays(5)));
    }

    [Fact]
    public async Task SessionsOfOtherFacilitiesAreNotMixedIn()
    {
        long one = AddFacility("One", days: 3);
        AddFacility("Two", days: 3);

        Assert.Equal(4, (await Schedule.SlotsOnAsync(one, Today.AddDays(1))).Count);
    }

    [Fact]
    public async Task ThePreviousMonthLinkIsOffForTheCurrentMonthAndOnForALaterOne()
    {
        long facility = AddFacility(days: 1);
        var current = await Schedule.MonthGridAsync(facility, Today.Year, Today.Month);
        var later = await Schedule.MonthGridAsync(facility, Today.AddMonths(2).Year, Today.AddMonths(2).Month);

        Assert.False(current.HasPrevious);
        Assert.True(later.HasPrevious);
        Assert.True(current.HasNext);
    }

    [Fact]
    public async Task TheGridTitleAndParametersNameTheMonth()
    {
        long facility = AddFacility(days: 1);

        var grid = await Schedule.MonthGridAsync(facility, 2030, 3);

        Assert.Equal("March 2030", grid.Title);
        Assert.Equal("2030-03", grid.Param);
        Assert.Equal("2030-02", grid.PrevParam);
        Assert.Equal("2030-04", grid.NextParam);
    }

    [Fact]
    public async Task TheGridStartsOnMondayWithPaddingBeforeTheFirstDay()
    {
        long facility = AddFacility(days: 1);

        // 1 Mar 2030 is a Friday, so four padding cells come first and 31 days follow
        var grid = await Schedule.MonthGridAsync(facility, 2030, 3);

        Assert.Equal(4, grid.Cells.TakeWhile(c => c.IsPadding).Count());
        Assert.Equal(31, grid.Cells.Count(c => !c.IsPadding));
        Assert.Equal(new DateOnly(2030, 3, 1), grid.Cells[4].Date);
    }

    [Fact]
    public async Task ASearchableMonthHasSelectableDatesAndAnEmptyOneDoesNot()
    {
        long facility = AddFacility(days: 3);

        var with = await Schedule.MonthGridAsync(facility, Today.Year, Today.Month);
        var without = await Schedule.MonthGridAsync(facility, 2040, 1);

        Assert.True(ScheduleService.HasSelectableDates(with));
        Assert.False(ScheduleService.HasSelectableDates(without));
    }

    [Theory]
    [InlineData("2031-07", 2031, 7)]
    [InlineData("2031-13", 0, 0)]
    [InlineData("garbage", 0, 0)]
    [InlineData(null, 0, 0)]
    public void TheMonthParameterFallsBackToTheCurrentMonth(string? value, int year, int month)
    {
        var (y, m) = ScheduleService.ParseMonth(value);

        if (year == 0)
        {
            Assert.Equal((Today.Year, Today.Month), (y, m));
        }
        else
        {
            Assert.Equal((year, month), (y, m));
        }
    }

    [Theory]
    [InlineData("2031-07-09", true)]
    [InlineData("2031-02-30", false)]
    [InlineData("09-07-2031", false)]
    [InlineData(null, false)]
    public void TheDateParameterIsParsedOrNull(string? value, bool valid)
    {
        Assert.Equal(valid, ScheduleService.ParseDate(value) is not null);
    }
}
