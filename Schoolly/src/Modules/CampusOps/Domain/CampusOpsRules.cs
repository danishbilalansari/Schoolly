namespace Schoolly.CampusOps.Domain;

/// <summary>
/// Pure campus operations rules for Phase 08 (library fines, hostel & transport capacity).
/// </summary>
public static class CampusOpsRules
{
    public static decimal CalculateLibraryFine(DateOnly dueDate, DateOnly returnedOn, decimal finePerDay = 10m)
    {
        if (finePerDay < 0m) throw new ArgumentOutOfRangeException(nameof(finePerDay));
        var overdueDays = returnedOn.DayNumber - dueDate.DayNumber;
        return overdueDays <= 0 ? 0m : decimal.Round(overdueDays * finePerDay, 2, MidpointRounding.AwayFromZero);
    }

    public static bool CanAllocateSeat(int currentOccupancy, int maxCapacity) =>
        maxCapacity > 0 && currentOccupancy >= 0 && currentOccupancy < maxCapacity;
}
