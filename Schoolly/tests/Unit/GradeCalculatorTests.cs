using Schoolly.Exams.Domain;

namespace Schoolly.UnitTests;

public class GradeCalculatorTests
{
    [Theory]
    [InlineData(100, 95, 95.00, "A+", 4.0, true)]
    [InlineData(100, 82, 82.00, "A",  3.7, true)]
    [InlineData(100, 74, 74.00, "B",  3.0, true)]
    [InlineData(100, 50, 50.00, "D",  1.5, true)]
    [InlineData(100, 39, 39.00, "F",  0.0, false)]
    [InlineData(75,  60, 80.00, "A",  3.7, true)]
    public void Calculates_percentage_grade_gpa_and_pass_status(
        decimal total, decimal obtained, decimal expectedPct, string expectedGrade, decimal expectedGpa, bool expectedPass)
    {
        var result = GradeCalculator.Calculate(total, obtained);

        Assert.Equal(expectedPct, result.Percentage);
        Assert.Equal(expectedGrade, result.Grade);
        Assert.Equal(expectedGpa, result.Gpa);
        Assert.Equal(expectedPass, result.IsPass);
    }

    [Fact]
    public void Rejects_invalid_marks_range()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => GradeCalculator.Calculate(0m, 0m));
        Assert.Throws<ArgumentOutOfRangeException>(() => GradeCalculator.Calculate(100m, 105m));
        Assert.Throws<ArgumentOutOfRangeException>(() => GradeCalculator.Calculate(100m, -1m));
    }
}
