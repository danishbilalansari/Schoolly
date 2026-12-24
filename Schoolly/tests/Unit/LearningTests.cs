using Schoolly.Learning.Domain;

namespace Schoolly.UnitTests;

public class LearningTests
{
    [Fact]
    public void Enforces_server_side_deadline()
    {
        var start = new DateTimeOffset(2026, 12, 24, 9, 0, 0, TimeSpan.Zero);
        var duration = TimeSpan.FromMinutes(30);

        Assert.True(OnlineTestRules.IsWithinDeadline(start, duration, start.AddMinutes(30)));
        Assert.False(OnlineTestRules.IsWithinDeadline(start, duration, start.AddMinutes(31)));
    }

    [Fact]
    public void Scores_attempt_and_strips_answer_key()
    {
        var q1 = new TestQuestion(Guid.NewGuid(), "2+2=?", ["3", "4", "5"], CorrectOptionIndex: 1, Marks: 5m);
        var q2 = new TestQuestion(Guid.NewGuid(), "3+3=?", ["5", "6", "7"], CorrectOptionIndex: 1, Marks: 5m);

        var publicQ = OnlineTestRules.StripAnswerKey(q1);
        Assert.Equal(q1.Prompt, publicQ.Prompt);

        var score = OnlineTestRules.ScoreAttempt([q1, q2], new Dictionary<Guid, int>
        {
            [q1.Id] = 1,
            [q2.Id] = 0,
        });
        Assert.Equal(5m, score);
    }
}
