using Schoolly.Attendance.Domain;
using Schoolly.Exams.Domain;
using Schoolly.Fees.Domain;
using Schoolly.Identity.Contracts;
using Schoolly.Identity.Domain;
using Schoolly.Identity.Infrastructure;

namespace Schoolly.UnitTests;

public class Phases1To5RulesTests
{
    [Fact]
    public void Totp_generates_and_verifies_six_digit_code()
    {
        var secret = TotpMfaService.GenerateSecret();
        var now = DateTimeOffset.UtcNow;
        var code = TotpMfaService.GenerateCode(secret, now);

        Assert.Equal(6, code.Length);
        Assert.True(TotpMfaService.VerifyCode(secret, code, now));
        Assert.False(TotpMfaService.VerifyCode(secret, "000000", now.AddHours(1)));
    }

    [Fact]
    public void Login_rate_limiter_locks_after_max_failures_and_resets()
    {
        var limiter = new LoginRateLimiter(maxFailedAttempts: 3, TimeSpan.FromMinutes(10));
        var now = DateTimeOffset.UtcNow;

        limiter.RecordFailure("user@school.pk", now);
        limiter.RecordFailure("user@school.pk", now);
        Assert.False(limiter.IsLockedOut("user@school.pk", now));

        limiter.RecordFailure("user@school.pk", now);
        Assert.True(limiter.IsLockedOut("user@school.pk", now));

        limiter.Reset("user@school.pk");
        Assert.False(limiter.IsLockedOut("user@school.pk", now));
    }

    [Fact]
    public void Permission_cache_uses_version_and_invalidates_user()
    {
        var cache = new PermissionCacheService();
        var schoolId = Guid.NewGuid();
        var userId = Guid.NewGuid();

        cache.Set(schoolId, userId, 1, ["students.profile.view:branch"]);
        Assert.Single(cache.Get(schoolId, userId, 1)!);
        Assert.Null(cache.Get(schoolId, userId, 2));

        cache.InvalidateUser(schoolId, userId);
        Assert.Null(cache.Get(schoolId, userId, 1));
    }

    [Fact]
    public void Approval_engine_blocks_self_approval_and_allows_other_approver()
    {
        var requester = Guid.NewGuid();
        var req = new ApprovalRequestDto(Guid.NewGuid(), "refund", Guid.NewGuid(), requester, "pending", "Duplicate");

        var self = ApprovalEngine.Decide(req, requester, approve: true);
        Assert.False(self.Allowed);
        Assert.Equal("self_approval_forbidden", self.ErrorCode);

        var other = ApprovalEngine.Decide(req, Guid.NewGuid(), approve: true);
        Assert.True(other.Allowed);
        Assert.Equal("approved", other.Status);
    }

    [Fact]
    public void Timetable_conflict_detector_catches_teacher_room_and_section_overlaps()
    {
        var teacher = Guid.NewGuid();
        var section = Guid.NewGuid();
        var room = Guid.NewGuid();
        var existing = new[]
        {
            new TimetableSlot(section, teacher, room, DayOfWeek.Monday, new TimeOnly(9, 0), new TimeOnly(10, 0)),
        };

        var candidate = new TimetableSlot(section, teacher, room, DayOfWeek.Monday, new TimeOnly(9, 30), new TimeOnly(10, 30));
        var conflicts = TimetableConflictDetector.FindConflicts(candidate, existing);

        Assert.Equal(3, conflicts.Count);
    }

    [Fact]
    public void Exam_lifecycle_rules_enforce_lock_publication_and_promotion()
    {
        Assert.False(ExamLifecycleRules.CanEnterMarks(paperLocked: true));
        Assert.False(ExamLifecycleRules.CanViewResult(isPublished: false, isFamilyOrStudent: true));
        Assert.True(ExamLifecycleRules.CanViewResult(isPublished: false, isFamilyOrStudent: false));

        var promoted = ExamLifecycleRules.EvaluatePromotion(new(Guid.NewGuid(), true, 72m));
        var retained = ExamLifecycleRules.EvaluatePromotion(new(Guid.NewGuid(), false, 72m));
        Assert.Equal("promoted", promoted.Outcome);
        Assert.Equal("retained", retained.Outcome);
    }

    [Fact]
    public void Fee_rules_allocate_oldest_first_and_enforce_refund_maker_checker()
    {
        var inv1 = Guid.NewGuid();
        var inv2 = Guid.NewGuid();
        var allocations = FeeRules.AllocateOldestFirst(6000m, [(inv1, 4000m), (inv2, 5000m)]);

        Assert.Equal(2, allocations.Count);
        Assert.Equal(4000m, allocations[0].AllocatedAmount);
        Assert.Equal(2000m, allocations[1].AllocatedAmount);

        var requester = Guid.NewGuid();
        Assert.False(FeeRules.CanApproveRefund(new(500m, requester, requester)).Allowed);
        Assert.Equal("requires_second_approver", FeeRules.CanApproveRefund(new(15000m, requester, Guid.NewGuid())).ErrorCode);
        Assert.True(FeeRules.IsDayCloseBalanced(openingCash: 1000m, cashCollected: 5000m, cashRefunded: 500m, countedCash: 5500m));
    }
}
