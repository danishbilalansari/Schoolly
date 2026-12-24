namespace Schoolly.Students.Contracts;

public sealed record EnrollStudentRequest(
    Guid StudentId,
    Guid AcademicYearId,
    Guid SectionId,
    Guid CampusId,
    string? RollNo = null);

public sealed record EnrollmentSummaryDto(
    Guid Id,
    Guid StudentId,
    Guid AcademicYearId,
    Guid SectionId,
    Guid CampusId,
    string? RollNo,
    string Status);
