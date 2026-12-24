using DocumentRecords.Core.Models;

namespace DocumentRecords.Core.Services;

public static class ExpiryCalculator
{
    public static int? DaysLeft(DateOnly? expiry, DateOnly today) =>
        expiry is null ? null : expiry.Value.DayNumber - today.DayNumber;

    public static ExpiryStatus GetStatus(DateOnly? expiry, DateOnly today, int reminderDays)
    {
        var days = DaysLeft(expiry, today);
        if (days is null) return ExpiryStatus.NoExpiry;
        if (days < 0) return ExpiryStatus.Expired;
        if (days <= Math.Max(0, reminderDays)) return ExpiryStatus.ExpiringSoon;
        return ExpiryStatus.Valid;
    }

    public static ExpiryStatus GetStatus(DocumentRecord doc, DateOnly today) =>
        GetStatus(doc.ExpiryDate, today, doc.ReminderDays);

    public static string Describe(DateOnly? expiry, DateOnly today)
    {
        var days = DaysLeft(expiry, today);
        return days switch
        {
            null => "No expiry",
            < -1 => $"Expired {-days} days ago",
            -1 => "Expired yesterday",
            0 => "Expires today",
            1 => "Expires tomorrow",
            < 365 => $"{days} days left",
            _ => LongDuration(expiry!.Value, today) + " left"
        };
    }

    /// <summary>"4 yrs 5 mo" style text for long periods; whole years only from 10 years.</summary>
    public static string LongDuration(DateOnly expiry, DateOnly today)
    {
        var months = (expiry.Year - today.Year) * 12 + expiry.Month - today.Month;
        if (expiry.Day < today.Day) months--;
        int years = months / 12, rest = months % 12;
        var y = years == 1 ? "1 yr" : $"{years} yrs";
        return years >= 10 || rest == 0 ? y : $"{y} {rest} mo";
    }

    /// <summary>How urgent a document is, 0..1, for the time-left bars and the countdown ring.</summary>
    public static double Urgency(DateOnly? expiry, DateOnly today, int reminderDays)
    {
        var days = DaysLeft(expiry, today);
        if (days is null) return 0.03;
        if (days < 0) return 1;
        var window = Math.Max(1, reminderDays);
        if (days <= window) return Math.Max(0.08, 1 - (double)days.Value / window);
        return Math.Clamp((double)window / days.Value, 0.03, 0.5);
    }

    /// <summary>Suggested reminder window per document type (passport renewals take longest).</summary>
    public static int DefaultReminderDays(DocumentType type) => type switch
    {
        DocumentType.Passport => 180,
        DocumentType.ResidencePermit => 120,
        DocumentType.Visa => 60,
        _ => 90
    };
}
