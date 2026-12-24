using Schoolly.Communication.Contracts;
using Schoolly.Communication.Domain;

namespace Schoolly.UnitTests;

public class CommunicationTests
{
    [Fact]
    public void Renders_bilingual_absence_alerts()
    {
        var date = new DateOnly(2026, 12, 24);

        var en = NotificationTemplates.RenderAbsenceAlert("Ali", date, "en");
        var ur = NotificationTemplates.RenderAbsenceAlert("علی", date, "ur");

        Assert.Contains("Ali", en);
        Assert.Contains("2026-12-24", en);
        Assert.Contains("علی", ur);
        Assert.Contains("غیر حاضر", ur);
    }

    [Fact]
    public void Emergency_messages_get_highest_priority_and_failover_order()
    {
        var plan = NotificationTemplates.BuildFailoverPlan(NotificationChannel.Sms, "School closed", isEmergency: true);

        Assert.Equal(NotificationChannel.Sms, plan[0].Channel);
        Assert.Equal(0, plan[0].Priority);
        Assert.Equal(4, plan.Count);
        Assert.Contains(plan, a => a.Channel == NotificationChannel.WhatsApp);
    }
}
