namespace Schoolly.HrPayroll.Contracts;

public sealed record PayrollRunRequest(
    Guid? CampusId,
    int Year,
    int Month,
    string IdempotencyKey);

public sealed record PayslipSummaryDto(
    Guid Id,
    Guid StaffId,
    Guid CampusId,
    int Year,
    int Month,
    decimal GrossAmount,
    decimal DeductionsAmount,
    decimal NetAmount,
    string Currency,
    string Status);
