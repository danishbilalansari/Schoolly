namespace Schoolly.Students.Contracts;

public sealed record CampusDto(
    Guid Id,
    Guid SchoolId,
    string Name,
    string Code,
    bool IsMain);

public sealed record StudentSummaryDto(
    Guid Id,
    Guid SchoolId,
    Guid CampusId,
    string AdmissionNo,
    string FullName,
    string Status);

public sealed record CreateStudentRequest(
    Guid CampusId,
    string AdmissionNo,
    string FirstName,
    string? LastName,
    DateOnly DateOfBirth,
    string? Gender,
    DateOnly AdmissionDate);
