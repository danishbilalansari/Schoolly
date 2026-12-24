namespace Schoolly.Attendance.Contracts;

public enum AttendanceStatus
{
    Present,
    Absent,
    Late,
    Excused,
}

public sealed record AttendanceEntryRequest(
    Guid EnrollmentId,
    AttendanceStatus Status,
    string? Remarks = null);

public sealed record MarkAttendanceBatchRequest(
    Guid SectionId,
    DateOnly Date,
    string IdempotencyKey,
    IReadOnlyList<AttendanceEntryRequest> Entries);

public sealed record AttendanceBatchResult(
    int Recorded,
    int IgnoredDuplicates,
    bool WasReplayed);

public sealed record AttendanceRecordDto(
    Guid Id,
    Guid EnrollmentId,
    Guid CampusId,
    DateOnly Date,
    string Status);
