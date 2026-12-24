namespace Schoolly.CampusOps.Contracts;

public sealed record BookLoanRequest(
    Guid CampusId,
    Guid BookCopyId,
    Guid BorrowerId,
    DateOnly DueDate);

public sealed record TransportAllocationDto(
    Guid StudentId,
    Guid CampusId,
    Guid RouteId,
    Guid StopId,
    bool IsActive);

public sealed record IncidentReportRequest(
    Guid CampusId,
    Guid StudentId,
    string Category,
    string Severity,
    string Summary);
