using Schoolly.CampusOps.Domain;

namespace Schoolly.UnitTests;

public class CampusOpsTests
{
    [Fact]
    public void Library_fine_is_zero_when_on_time_and_scales_when_overdue()
    {
        var due = new DateOnly(2026, 12, 10);
        Assert.Equal(0m, CampusOpsRules.CalculateLibraryFine(due, due));
        Assert.Equal(0m, CampusOpsRules.CalculateLibraryFine(due, due.AddDays(-2)));
        Assert.Equal(50m, CampusOpsRules.CalculateLibraryFine(due, due.AddDays(5), finePerDay: 10m));
    }

    [Fact]
    public void Seat_allocation_respects_capacity()
    {
        Assert.True(CampusOpsRules.CanAllocateSeat(29, 30));
        Assert.False(CampusOpsRules.CanAllocateSeat(30, 30));
    }
}
