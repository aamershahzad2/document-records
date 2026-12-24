using DocumentRecords.Core.Models;
using DocumentRecords.Core.Services;

namespace DocumentRecords.App.ViewModels;

/// <summary>Read-only view of one document, shared by every page.</summary>
public class DocumentItemViewModel
{
    public DocumentItemViewModel(DocumentRecord record, DateOnly today)
    {
        Record = record;
        Today = today;
        Status = ExpiryCalculator.GetStatus(record, today);
        DaysLeft = ExpiryCalculator.DaysLeft(record.ExpiryDate, today);
        Urgency = ExpiryCalculator.Urgency(record.ExpiryDate, today, record.ReminderDays);
        TimeLeft = Status switch
        {
            ExpiryStatus.NoExpiry => "No expiry",
            ExpiryStatus.Expired => DaysLeft == -1 ? "Expired yesterday" : $"Expired {-DaysLeft} days ago",
            _ => ExpiryCalculator.Describe(record.ExpiryDate, today)
        };
    }

    public DocumentRecord Record { get; }
    public DateOnly Today { get; }
    public int Id => Record.Id;
    public DocumentType Type => Record.Type;
    public string TypeName => Record.DisplayType;
    public string Country => Record.Country;
    public string HolderName => Record.HolderName;
    public string DocumentNumber => Record.DocumentNumber;
    public string CountryAndHolder => $"{Country} · {HolderName}";
    public string HolderAndExpiry => $"{HolderName} · {ExpiryText}";
    public string ExpiryText => Record.ExpiryDate?.ToString("dd MMM yyyy") ?? "—";
    public string IssueText => Record.IssueDate?.ToString("dd MMM yyyy") ?? "—";
    public string DayText => Record.ExpiryDate?.ToString("dd") ?? "—";
    public string MonthText => Record.ExpiryDate?.ToString("MMM").ToUpperInvariant() ?? "";
    public DateOnly SortExpiry => Record.ExpiryDate ?? DateOnly.MaxValue;
    public ExpiryStatus Status { get; }
    public int? DaysLeft { get; }
    public double Urgency { get; }
    public string TimeLeft { get; }
    public string StatusText => Status switch
    {
        ExpiryStatus.Expired => "Expired",
        ExpiryStatus.ExpiringSoon => "Expiring soon",
        ExpiryStatus.Valid => "Valid",
        _ => "No expiry"
    };
    public bool IsAttention => Status is ExpiryStatus.Expired or ExpiryStatus.ExpiringSoon;
    public bool IsSnoozed => Record.SnoozedUntil is { } s && s > Today;
    public bool NeedsReminder => IsAttention && !IsSnoozed;
    public bool HasScan => !string.IsNullOrEmpty(Record.ScanFileName);
    public string Notes => Record.Notes ?? "";

    public bool Matches(string? search)
    {
        if (string.IsNullOrWhiteSpace(search)) return true;
        var s = search.Trim();
        return new[] { TypeName, Country, HolderName, DocumentNumber, Notes, Record.IssuingAuthority ?? "" }
            .Any(x => x.Contains(s, StringComparison.OrdinalIgnoreCase));
    }

    public static string CountryAdjective(string country) => country.Trim().ToLowerInvariant() switch
    {
        "pakistan" => "Pakistani",
        "germany" => "German",
        "united kingdom" => "British",
        "united arab emirates" => "UAE",
        "saudi arabia" => "Saudi",
        _ => country.Trim()
    };
}
