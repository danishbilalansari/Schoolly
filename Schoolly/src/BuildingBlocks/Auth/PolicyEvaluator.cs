using System.Text.Json;

namespace Schoolly.BuildingBlocks.Auth;

/// <summary>
/// Safe interpreter for data-driven access policy conditions (ACCESS-CONTROL.md §6.2).
/// Supports: all, any, not, and leaf comparisons (=, !=, &gt;, &lt;, in) on named facts.
/// Never executes arbitrary code or expressions.
/// </summary>
public static class PolicyEvaluator
{
    public static bool Evaluate(
        JsonElement condition,
        IReadOnlyDictionary<string, object?> facts,
        IReadOnlyDictionary<string, object?>? parameters = null)
    {
        if (condition.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        if (condition.TryGetProperty("all", out var allElement) && allElement.ValueKind == JsonValueKind.Array)
        {
            foreach (var child in allElement.EnumerateArray())
            {
                if (!Evaluate(child, facts, parameters))
                {
                    return false;
                }
            }

            return true;
        }

        if (condition.TryGetProperty("any", out var anyElement) && anyElement.ValueKind == JsonValueKind.Array)
        {
            foreach (var child in anyElement.EnumerateArray())
            {
                if (Evaluate(child, facts, parameters))
                {
                    return true;
                }
            }

            return false;
        }

        if (condition.TryGetProperty("not", out var notElement))
        {
            return !Evaluate(notElement, facts, parameters);
        }

        if (!condition.TryGetProperty("fact", out var factProp) ||
            !condition.TryGetProperty("op", out var opProp))
        {
            return false;
        }

        var factName = factProp.GetString();
        var op = opProp.GetString();
        if (string.IsNullOrWhiteSpace(factName) || string.IsNullOrWhiteSpace(op))
        {
            return false;
        }

        if (!facts.TryGetValue(factName, out var actual))
        {
            return false;
        }

        var expected = ResolveExpected(condition, parameters);

        return op switch
        {
            "=" => EqualsNormalized(actual, expected),
            "!=" => !EqualsNormalized(actual, expected),
            ">" => CompareNumbers(actual, expected) is > 0,
            "<" => CompareNumbers(actual, expected) is < 0,
            "in" => IsInSet(actual, expected),
            _ => false,
        };
    }

    private static object? ResolveExpected(JsonElement condition, IReadOnlyDictionary<string, object?>? parameters)
    {
        if (condition.TryGetProperty("param", out var paramProp))
        {
            var paramName = paramProp.GetString();
            if (paramName is not null && parameters is not null && parameters.TryGetValue(paramName, out var paramVal))
            {
                return paramVal;
            }

            return null;
        }

        return condition.TryGetProperty("value", out var valueProp)
            ? UnwrapJson(valueProp)
            : null;
    }

    private static object? UnwrapJson(JsonElement element) => element.ValueKind switch
    {
        JsonValueKind.String => element.GetString(),
        JsonValueKind.Number => element.TryGetDecimal(out var d) ? d : element.GetDouble(),
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        JsonValueKind.Array => element.EnumerateArray().Select(UnwrapJson).ToList(),
        _ => null,
    };

    private static bool EqualsNormalized(object? a, object? b)
    {
        if (a is null && b is null) return true;
        if (a is null || b is null) return false;
        if (TryToDecimal(a, out var da) && TryToDecimal(b, out var db)) return da == db;
        return string.Equals(a.ToString(), b.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    private static int? CompareNumbers(object? a, object? b)
    {
        if (TryToDecimal(a, out var da) && TryToDecimal(b, out var db))
        {
            return da.CompareTo(db);
        }

        return null;
    }

    private static bool IsInSet(object? actual, object? expected)
    {
        if (expected is IEnumerable<object?> list)
        {
            return list.Any(item => EqualsNormalized(actual, item));
        }

        return false;
    }

    private static bool TryToDecimal(object? value, out decimal result)
    {
        switch (value)
        {
            case decimal d:
                result = d;
                return true;
            case int i:
                result = i;
                return true;
            case long l:
                result = l;
                return true;
            case double dbl:
                result = Convert.ToDecimal(dbl);
                return true;
            default:
                return decimal.TryParse(value?.ToString(), out result);
        }
    }
}
