using Schoolly.Communication.Contracts;

namespace Schoolly.Communication.Domain;

public sealed record NotificationAttempt(NotificationChannel Channel, string MessageBody, int Priority);

/// <summary>
/// Phase 06 notification routing, failover ordering, and bilingual (English/Urdu) template rendering.
/// Emergency messages always get priority 0 so they are never delayed by bulk sends.
/// </summary>
public static class NotificationTemplates
{
    public static readonly IReadOnlyList<NotificationChannel> DefaultFailoverOrder =
    [
        NotificationChannel.WhatsApp,
        NotificationChannel.Sms,
        NotificationChannel.Email,
        NotificationChannel.InApp,
    ];

    public static string RenderAbsenceAlert(string studentName, DateOnly date, string locale) =>
        string.Equals(locale, "ur", StringComparison.OrdinalIgnoreCase)
            ? $"اطلاع: آپ کا بچہ/بچی {studentName} مورخہ {date:yyyy-MM-dd} کو غیر حاضر ہے۔"
            : $"Notice: Your child {studentName} was marked absent on {date:yyyy-MM-dd}.";

    public static IReadOnlyList<NotificationAttempt> BuildFailoverPlan(
        NotificationChannel preferred,
        string body,
        bool isEmergency = false)
    {
        var priority = isEmergency ? 0 : 10;
        var channels = new List<NotificationChannel> { preferred };
        foreach (var ch in DefaultFailoverOrder)
        {
            if (!channels.Contains(ch)) channels.Add(ch);
        }

        return channels.Select(c => new NotificationAttempt(c, body, priority)).ToList();
    }
}
