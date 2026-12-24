using System.Text.Json;
using Schoolly.BuildingBlocks.Auth;

namespace Schoolly.UnitTests;

public class PolicyEvaluatorTests
{
    [Fact]
    public void Attendance_edit_window_policy_matches_when_age_exceeds_param()
    {
        using var doc = JsonDocument.Parse("""
            { "fact": "resource.age_hours", "op": ">", "param": "hours" }
            """);

        var facts = new Dictionary<string, object?> { ["resource.age_hours"] = 30 };
        var parameters = new Dictionary<string, object?> { ["hours"] = 24 };

        Assert.True(PolicyEvaluator.Evaluate(doc.RootElement, facts, parameters));
    }

    [Fact]
    public void Attendance_edit_window_policy_does_not_match_within_window()
    {
        using var doc = JsonDocument.Parse("""
            { "fact": "resource.age_hours", "op": ">", "param": "hours" }
            """);

        var facts = new Dictionary<string, object?> { ["resource.age_hours"] = 12 };
        var parameters = new Dictionary<string, object?> { ["hours"] = 24 };

        Assert.False(PolicyEvaluator.Evaluate(doc.RootElement, facts, parameters));
    }

    [Fact]
    public void All_and_not_combinators_work()
    {
        using var doc = JsonDocument.Parse("""
            {
              "all": [
                { "fact": "resource.status", "op": "in", "value": ["draft", "submitted"] },
                { "not": { "fact": "resource.paper_locked", "op": "=", "value": true } }
              ]
            }
            """);

        var facts = new Dictionary<string, object?>
        {
            ["resource.status"] = "draft",
            ["resource.paper_locked"] = false,
        };

        Assert.True(PolicyEvaluator.Evaluate(doc.RootElement, facts));
    }
}
