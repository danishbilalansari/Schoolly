using Schoolly.Fees.Domain;

namespace Schoolly.UnitTests;

public class JournalValidatorTests
{
    [Fact]
    public void Balanced_double_entry_journal_is_valid()
    {
        var lines = new[]
        {
            new JournalLine(Guid.NewGuid(), Debit: 5000m, Credit: 0m, "PKR"),
            new JournalLine(Guid.NewGuid(), Debit: 0m, Credit: 5000m, "PKR"),
        };

        var result = JournalValidator.Validate(lines);

        Assert.True(result.IsValid);
        Assert.Null(result.ErrorCode);
    }

    [Fact]
    public void Unbalanced_journal_is_rejected()
    {
        var lines = new[]
        {
            new JournalLine(Guid.NewGuid(), Debit: 5000m, Credit: 0m, "PKR"),
            new JournalLine(Guid.NewGuid(), Debit: 0m, Credit: 4500m, "PKR"),
        };

        var result = JournalValidator.Validate(lines);

        Assert.False(result.IsValid);
        Assert.Equal("journal_unbalanced", result.ErrorCode);
    }

    [Fact]
    public void Mixed_currencies_are_rejected()
    {
        var lines = new[]
        {
            new JournalLine(Guid.NewGuid(), Debit: 100m, Credit: 0m, "PKR"),
            new JournalLine(Guid.NewGuid(), Debit: 0m, Credit: 100m, "USD"),
        };

        var result = JournalValidator.Validate(lines);

        Assert.False(result.IsValid);
        Assert.Equal("journal_mixed_currencies", result.ErrorCode);
    }

    [Fact]
    public void Single_line_journal_is_rejected()
    {
        var result = JournalValidator.Validate([new JournalLine(Guid.NewGuid(), 100m, 0m)]);

        Assert.False(result.IsValid);
        Assert.Equal("journal_requires_two_lines", result.ErrorCode);
    }
}
