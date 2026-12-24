namespace Schoolly.Learning.Contracts;

public sealed record AssignmentDto(
    Guid Id,
    Guid CourseId,
    Guid CampusId,
    string Title,
    DateTimeOffset DueAt,
    decimal MaxMarks);

public sealed record SubmitAssignmentRequest(
    Guid AssignmentId,
    Guid StudentId,
    string? ContentText,
    Guid? AttachmentFileId);
