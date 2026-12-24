namespace Schoolly.Exams.Domain;

public sealed record GradeBand(string Label, decimal MinPercentage, decimal Gpa);

public sealed record ExamResultCalculation(
    decimal TotalMarks,
    decimal ObtainedMarks,
    decimal Percentage,
    string Grade,
    decimal Gpa,
    bool IsPass);

/// <summary>
/// Pure, deterministic exam calculation engine (no database or I/O dependencies).
/// Uses decimal arithmetic only and configurable grading bands.
/// </summary>
public static class GradeCalculator
{
    public static readonly IReadOnlyList<GradeBand> DefaultScale =
    [
        new("A+", 90m, 4.0m),
        new("A",  80m, 3.7m),
        new("B",  70m, 3.0m),
        new("C",  60m, 2.3m),
        new("D",  50m, 1.5m),
        new("F",   0m, 0.0m),
    ];

    public static ExamResultCalculation Calculate(
        decimal totalMarks,
        decimal obtainedMarks,
        decimal passPercentage = 40m,
        IReadOnlyList<GradeBand>? scale = null)
    {
        if (totalMarks <= 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(totalMarks), "Total marks must be greater than zero.");
        }

        if (obtainedMarks < 0m || obtainedMarks > totalMarks)
        {
            throw new ArgumentOutOfRangeException(nameof(obtainedMarks), "Obtained marks must be between 0 and total marks.");
        }

        var percentage = decimal.Round((obtainedMarks / totalMarks) * 100m, 2, MidpointRounding.AwayFromZero);
        var bands = (scale ?? DefaultScale).OrderByDescending(b => b.MinPercentage).ToList();
        var band = bands.FirstOrDefault(b => percentage >= b.MinPercentage) ?? new GradeBand("F", 0m, 0.0m);

        return new ExamResultCalculation(
            TotalMarks: totalMarks,
            ObtainedMarks: obtainedMarks,
            Percentage: percentage,
            Grade: band.Label,
            Gpa: band.Gpa,
            IsPass: percentage >= passPercentage);
    }
}
