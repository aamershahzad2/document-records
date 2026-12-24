using System.Globalization;
using DocumentRecords.Core.Models;

namespace DocumentRecords.Core.Services;

public enum WhatsAppAlertStage { Window, Days30, Days7, Expired }

/// <param name="Key">Unique per document, expiry date and stage; stored once sent.</param>
/// <param name="AlsoCovers">Keys of less urgent stages this alert makes redundant.</param>
public sealed record WhatsAppAlert(DocumentRecord Document, WhatsAppAlertStage Stage, int DaysLeft,
    string Key, IReadOnlyList<string> AlsoCovers)
{
    /// <summary>The five values for the template's {{1}}..{{5}} placeholders.</summary>
    public IReadOnlyList<string> TemplateValues(DateOnly today) =>
    [
        Document.DisplayType,
        string.IsNullOrWhiteSpace(Document.DocumentNumber) ? "-" : Document.DocumentNumber.Trim(),
        string.IsNullOrWhiteSpace(Document.HolderName) ? "-" : Document.HolderName.Trim(),
        Document.ExpiryDate!.Value.ToString("dd MMM yyyy", CultureInfo.InvariantCulture),
        ExpiryCalculator.Describe(Document.ExpiryDate, today)
    ];
}

/// <summary>Decides which WhatsApp alerts are due. Pure logic, no sending.</summary>
public static class WhatsAppAlertPlanner
{
    public static string KeyFor(DocumentRecord doc, WhatsAppAlertStage stage) =>
        $"{doc.Id}|{doc.ExpiryDate:yyyy-MM-dd}|{stage}";

    /// <summary>
    /// One alert per document at most: the most urgent stage reached that was not sent yet.
    /// Stages: the document's own warning window, 30 and 7 days left (optional, only when inside
    /// the window), and expired. A renewed document has a new expiry date, so its alerts start over.
    /// </summary>
    public static IReadOnlyList<WhatsAppAlert> Plan(IEnumerable<DocumentRecord> documents, DateOnly today,
        IReadOnlySet<string> sent, bool extraReminders = true)
    {
        var result = new List<WhatsAppAlert>();
        foreach (var doc in documents)
        {
            if (ExpiryCalculator.DaysLeft(doc.ExpiryDate, today) is not { } days) continue;
            if (doc.SnoozedUntil is { } snooze && snooze > today) continue;
            var window = Math.Max(0, doc.ReminderDays);

            var reached = new List<WhatsAppAlertStage>();          // least to most urgent
            if (days <= window) reached.Add(WhatsAppAlertStage.Window);
            if (extraReminders && window > 30 && days <= 30) reached.Add(WhatsAppAlertStage.Days30);
            if (extraReminders && window > 7 && days <= 7) reached.Add(WhatsAppAlertStage.Days7);
            if (days < 0) reached.Add(WhatsAppAlertStage.Expired);
            if (reached.Count == 0) continue;

            var top = reached[^1];
            var key = KeyFor(doc, top);
            if (sent.Contains(key)) continue;
            var covers = reached.Take(reached.Count - 1).Select(s => KeyFor(doc, s)).ToList();
            result.Add(new WhatsAppAlert(doc, top, days, key, covers));
        }
        return result.OrderBy(a => a.DaysLeft).ToList();
    }

    /// <summary>Digits only, as the Cloud API expects: "+49 151 234" and "0049151234" become "49151234".</summary>
    public static string NormalizePhone(string? number)
    {
        var digits = new string((number ?? "").Where(char.IsDigit).ToArray());
        return digits.StartsWith("00") ? digits[2..] : digits;
    }
}
