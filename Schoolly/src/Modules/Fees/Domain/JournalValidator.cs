namespace Schoolly.Fees.Domain;

public sealed record JournalLine(
    Guid AccountId,
    decimal Debit,
    decimal Credit,
    string Currency = "PKR");

public sealed record JournalValidationResult(bool IsValid, string? ErrorCode = null);

/// <summary>
/// Pure double-entry accounting invariant checker (CLAUDE.md §4).
/// Every posted journal entry must have >= 2 lines, single currency, non-negative amounts,
/// each line strictly debit OR credit, and total debits == total credits.
/// </summary>
public static class JournalValidator
{
    public static JournalValidationResult Validate(IReadOnlyList<JournalLine> lines)
    {
        if (lines.Count < 2)
        {
            return new(false, "journal_requires_two_lines");
        }

        var currency = lines[0].Currency.Trim().ToUpperInvariant();
        decimal totalDebit = 0m;
        decimal totalCredit = 0m;

        foreach (var line in lines)
        {
            if (!string.Equals(line.Currency.Trim(), currency, StringComparison.OrdinalIgnoreCase))
            {
                return new(false, "journal_mixed_currencies");
            }

            if (line.Debit < 0m || line.Credit < 0m)
            {
                return new(false, "journal_negative_amount");
            }

            if ((line.Debit > 0m && line.Credit > 0m) || (line.Debit == 0m && line.Credit == 0m))
            {
                return new(false, "journal_line_must_be_debit_or_credit");
            }

            totalDebit += decimal.Round(line.Debit, 2, MidpointRounding.AwayFromZero);
            totalCredit += decimal.Round(line.Credit, 2, MidpointRounding.AwayFromZero);
        }

        return totalDebit == totalCredit
            ? new(true)
            : new(false, "journal_unbalanced");
    }
}
