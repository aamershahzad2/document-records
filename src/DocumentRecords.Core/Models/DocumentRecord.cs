namespace DocumentRecords.Core.Models;

public class DocumentRecord
{
    public int Id { get; set; }
    public DocumentType Type { get; set; }
    /// <summary>Free text title, for example "Birth certificate" when Type is Other.</summary>
    public string? Title { get; set; }
    public string Country { get; set; } = "";
    public string HolderName { get; set; } = "";
    public string DocumentNumber { get; set; } = "";
    public string? IssuingAuthority { get; set; }
    public DateOnly? IssueDate { get; set; }
    public DateOnly? ExpiryDate { get; set; }
    /// <summary>Warn this many days before the expiry date.</summary>
    public int ReminderDays { get; set; } = 90;
    public string? Notes { get; set; }
    /// <summary>File name of the attached scan inside the app's scans folder.</summary>
    public string? ScanFileName { get; set; }
    /// <summary>The scan's original file name, shown in the app.</summary>
    public string? ScanOriginalName { get; set; }
    /// <summary>Reminders for this document are paused until this date.</summary>
    public DateOnly? SnoozedUntil { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime UpdatedAt { get; set; } = DateTime.Now;

    public string DisplayType => Type == DocumentType.Other && !string.IsNullOrWhiteSpace(Title)
        ? Title!
        : (Type, Country?.Trim().ToLowerInvariant()) switch
        {
            (DocumentType.NationalIdCard, "pakistan") => "CNIC / NICOP",
            (DocumentType.NationalIdCard, "germany") => "Personalausweis",
            (DocumentType.Passport, "germany") => "Reisepass",
            (DocumentType.ResidencePermit, "germany") => "Residence permit (eAT)",
            _ => Type.ToDisplay()
        };
}
