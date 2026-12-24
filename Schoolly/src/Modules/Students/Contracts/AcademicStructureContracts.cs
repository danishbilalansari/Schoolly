namespace Schoolly.Students.Contracts;

public sealed record AcademicYearDto(
    Guid Id,
    string Name,
    DateOnly StartDate,
    DateOnly EndDate,
    bool IsCurrent);

public sealed record SchoolClassDto(
    Guid Id,
    string Name,
    int Level);

public sealed record SectionDto(
    Guid Id,
    Guid AcademicYearId,
    Guid ClassId,
    Guid CampusId,
    string Name,
    int? Capacity);
