namespace DocumentRecords.Core.Models;

public enum ActivityKind { Created, Updated, ScanAttached, ScanRemoved, Renewed, Snoozed, Expired, ReminderShown, WhatsAppSent }

public class ActivityEntry
{
    public int Id { get; set; }
    public int DocumentId { get; set; }
    public DateTime At { get; set; } = DateTime.Now;
    public ActivityKind Kind { get; set; }
    public string Text { get; set; } = "";
}
