namespace Schoolly.Communication.Contracts;

public enum NotificationChannel
{
    InApp,
    Sms,
    WhatsApp,
    Email,
    Push,
}

public sealed record QueueAbsenceAlertRequest(
    Guid CampusId,
    Guid StudentId,
    Guid GuardianId,
    DateOnly AbsenceDate,
    string Locale,
    NotificationChannel PreferredChannel,
    string IdempotencyKey);

public sealed record NotificationResult(
    Guid MessageId,
    string Status,
    bool WasDeduplicated);
