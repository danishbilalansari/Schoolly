namespace Schoolly.Attendance.Domain;

public sealed record TimetableSlot(
    Guid SectionId,
    Guid TeacherId,
    Guid? RoomId,
    DayOfWeek Day,
    TimeOnly StartTime,
    TimeOnly EndTime);

public sealed record TimetableConflict(string ConflictType, string Message);

/// <summary>
/// Pure timetable conflict detector for Phase 03.
/// Detects teacher double-booking, room double-booking, and section overlap.
/// </summary>
public static class TimetableConflictDetector
{
    public static IReadOnlyList<TimetableConflict> FindConflicts(TimetableSlot candidate, IEnumerable<TimetableSlot> existing)
    {
        var conflicts = new List<TimetableConflict>();

        foreach (var slot in existing)
        {
            if (slot.Day != candidate.Day) continue;
            var overlaps = candidate.StartTime < slot.EndTime && slot.StartTime < candidate.EndTime;
            if (!overlaps) continue;

            if (slot.TeacherId == candidate.TeacherId)
                conflicts.Add(new("teacher_conflict", $"Teacher is already scheduled {slot.StartTime}-{slot.EndTime}."));

            if (slot.SectionId == candidate.SectionId)
                conflicts.Add(new("section_conflict", $"Section already has a class {slot.StartTime}-{slot.EndTime}."));

            if (candidate.RoomId.HasValue && slot.RoomId == candidate.RoomId)
                conflicts.Add(new("room_conflict", $"Room is already occupied {slot.StartTime}-{slot.EndTime}."));
        }

        return conflicts;
    }

    public static bool CanEditAttendance(DateOnly attendanceDate, DateTimeOffset utcNow, int editWindowHours = 24)
    {
        var attendanceStart = attendanceDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        return (utcNow.UtcDateTime - attendanceStart).TotalHours <= editWindowHours;
    }
}
