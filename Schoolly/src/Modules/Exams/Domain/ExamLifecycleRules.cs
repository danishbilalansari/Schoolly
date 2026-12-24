namespace Schoolly.Exams.Domain;

public sealed record PromotionCandidate(Guid StudentId, bool PassedAllCoreSubjects, decimal OverallPercentage);
public sealed record PromotionDecision(Guid StudentId, string Outcome, string Reason);

/// <summary>
/// Pure exam publication, marks lock, and promotion policy rules for Phase 04.
/// </summary>
public static class ExamLifecycleRules
{
    public static bool CanEnterMarks(bool paperLocked) => !paperLocked;

    public static bool CanViewResult(bool isPublished, bool isFamilyOrStudent) =>
        !isFamilyOrStudent || isPublished;

    public static PromotionDecision EvaluatePromotion(PromotionCandidate candidate, decimal minimumPercentage = 40m)
    {
        if (candidate.PassedAllCoreSubjects && candidate.OverallPercentage >= minimumPercentage)
        {
            return new(candidate.StudentId, "promoted", "Passed core subjects and minimum percentage.");
        }

        return new(candidate.StudentId, "retained", "Did not meet promotion criteria.");
    }
}
