namespace ReminderEngine.Api.Tests.Infrastructure;

/// <summary>Synthetic request bodies, written as plain objects so tests send exactly the JSON a client would.</summary>
internal static class Requests
{
    public static object DueSoonRule(string name = "Certificate due in 3 days") => new
    {
        name,
        condition = new { type = "DaysBeforeDate", field = "DueDate", days = 3 },
        action = new { channel = "Email", template = "Reminder: {title} is due soon." },
        timeZoneId = "America/Los_Angeles",
        sendAt = "09:00:00",
    };

    public static object FixedDateRule() => new
    {
        name = "Quarter-end review",
        condition = new { type = "OnFixedDate", date = "2026-03-31" },
        action = new { channel = "Sms", template = "Quarter-end review today." },
        timeZoneId = "America/Los_Angeles",
    };

    public static object CertificateItem() => new
    {
        title = "Renew test certificate",
        owner = new { name = "Test Owner", email = "owner@example.com", phone = "+15555550100" },
        dates = new Dictionary<string, string> { ["DueDate"] = "2026-03-05" },
    };
}
