namespace Schoolly.Analytics.Contracts;

public sealed record ReportQueryRequest(
    string ReportKey,
    Guid? CampusId,
    DateOnly? FromDate,
    DateOnly? ToDate,
    IReadOnlyDictionary<string, string>? Filters = null);

public sealed record AssistantQueryRequest(
    string Prompt,
    Guid? CampusId,
    string Locale = "en");

public sealed record AssistantQueryResponse(
    string Answer,
    IReadOnlyList<string> Sources);
