namespace Schoolly.Identity.Contracts;

public sealed record SchoolProvisioningRequest(
    string Name,
    string Slug,
    string MainCampusName,
    string MainCampusCode,
    string TimeZone = "Asia/Karachi",
    string CurrencyCode = "PKR");

public sealed record SchoolProvisioningResult(
    Guid SchoolId,
    Guid MainCampusId,
    bool AccessProvisioned);
