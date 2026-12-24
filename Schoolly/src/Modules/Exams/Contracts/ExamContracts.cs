namespace Schoolly.Exams.Contracts;

public sealed record EnterMarkRequest(
    Guid ExamPaperId,
    Guid EnrollmentId,
    decimal ObtainedMarks,
    bool IsAbsent = false,
    string? Remarks = null);

public sealed record ReportCardSummaryDto(
    Guid StudentId,
    Guid CampusId,
    Guid ExamTermId,
    decimal TotalMarks,
    decimal ObtainedMarks,
    decimal Percentage,
    string Grade,
    bool IsPublished);
