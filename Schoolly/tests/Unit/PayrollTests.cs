using Schoolly.HrPayroll.Domain;

namespace Schoolly.UnitTests;

public class PayrollTests
{
    [Fact]
    public void Calculates_payroll_with_configurable_rates()
    {
        var rules = new PayrollRulesConfig(IncomeTaxRatePercent: 5m, ProvidentFundRatePercent: 10m);
        var result = PayrollCalculator.Calculate(
            basicSalary: 50_000m,
            allowances: 10_000m,
            workingDays: 20,
            unpaidLeaveDays: 2,
            rules);

        Assert.Equal(60_000m, result.GrossSalary);
        Assert.Equal(5_000m, result.UnpaidLeaveDeduction);
        Assert.Equal(2_750m, result.TaxDeduction);
        Assert.Equal(5_000m, result.ProvidentFundDeduction);
        Assert.Equal(12_750m, result.TotalDeductions);
        Assert.Equal(47_250m, result.NetSalary);
    }

    [Fact]
    public void Enforces_maker_checker_on_payroll_approval()
    {
        var preparer = Guid.NewGuid();
        Assert.False(PayrollCalculator.CanApprovePayrollRun(preparer, preparer));
        Assert.True(PayrollCalculator.CanApprovePayrollRun(preparer, Guid.NewGuid()));
    }
}
