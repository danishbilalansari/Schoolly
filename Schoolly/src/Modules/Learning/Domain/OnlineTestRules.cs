namespace Schoolly.Learning.Domain;

public sealed record TestQuestion(Guid Id, string Prompt, IReadOnlyList<string> Options, int CorrectOptionIndex, decimal Marks);
public sealed record PublicTestQuestion(Guid Id, string Prompt, IReadOnlyList<string> Options, decimal Marks);

/// <summary>
/// Server-side online test rules for Phase 09.
/// Enforces server-side timing and ensures answer keys are never sent to the browser.
/// </summary>
public static class OnlineTestRules
{
    public static bool IsWithinDeadline(DateTimeOffset startedAtUtc, TimeSpan duration, DateTimeOffset submittedAtUtc) =>
        submittedAtUtc >= startedAtUtc && submittedAtUtc <= startedAtUtc.Add(duration);

    public static PublicTestQuestion StripAnswerKey(TestQuestion question) =>
        new(question.Id, question.Prompt, question.Options, question.Marks);

    public static decimal ScoreAttempt(
        IReadOnlyList<TestQuestion> questions,
        IReadOnlyDictionary<Guid, int> answers)
    {
        decimal total = 0m;
        foreach (var q in questions)
        {
            if (answers.TryGetValue(q.Id, out var selected) && selected == q.CorrectOptionIndex)
            {
                total += q.Marks;
            }
        }

        return total;
    }
}
