namespace Schoolly.HrPayroll.Domain;

public sealed record PayrollRulesConfig(
    decimal IncomeTaxRatePercent = 0m,
    decimal ProvidentFundRatePercent = 0m,
    decimal UnpaidLeaveDailyDeductionRate = 1m);

public sealed record PayrollCalculationResult(
    decimal GrossSalary,
    decimal UnpaidLeaveDeduction,
    decimal TaxDeduction,
    decimal ProvidentFundDeduction,
    decimal TotalDeductions,
    decimal NetSalary);

/// <summary>
/// Pure decimal-only payroll calculator for Phase 07.
/// Statutory tax/contribution rates are strictly configurable (never hardcoded).
/// </summary>
public static class PayrollCalculator
{
    public static PayrollCalculationResult Calculate(
        decimal basicSalary,
        decimal allowances,
        int workingDays,
        int unpaidLeaveDays,
        PayrollRulesConfig rules)
    {
        if (basicSalary < 0m || allowances < 0m)
            throw new ArgumentOutOfRangeException(nameof(basicSalary), "Salary and allowances cannot be negative.");

        if (workingDays <= 0)
            throw new ArgumentOutOfRangeException(nameof(workingDays), "Working days must be greater than zero.");

        if (unpaidLeaveDays < 0 || unpaidLeaveDays > workingDays)
            throw new ArgumentOutOfRangeException(nameof(unpaidLeaveDays), "Invalid unpaid leave days.");

        var gross = Round2(basicSalary + allowances);
        var dailyRate = basicSalary / workingDays;
        var unpaidDeduction = Round2(dailyRate * unpaidLeaveDays * rules.UnpaidLeaveDailyDeductionRate);
        var taxable = Math.Max(0m, gross - unpaidDeduction);
        var tax = Round2(taxable * (rules.IncomeTaxRatePercent / 100m));
        var pf = Round2(basicSalary * (rules.ProvidentFundRatePercent / 100m));
        var totalDeductions = Round2(unpaidDeduction + tax + pf);
        var net = Math.Max(0m, Round2(gross - totalDeductions));

        return new PayrollCalculationResult(gross, unpaidDeduction, tax, pf, totalDeductions, net);
    }

    public static bool CanApprovePayrollRun(Guid preparedByUserId, Guid approverUserId) =>
        preparedByUserId != approverUserId;

    private static decimal Round2(decimal value) => decimal.Round(value, 2, MidpointRounding.AwayFromZero);
}
