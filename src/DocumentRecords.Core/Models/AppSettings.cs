using System.Text.Json;

namespace DocumentRecords.Core.Models;

public enum AppTheme { Light, Dark, System }

public class AppSettings
{
    public AppTheme Theme { get; set; } = AppTheme.Light;
    public string Accent { get; set; } = "#4F46E5";
    public bool CompactRows { get; set; }
    public bool StartupReminder { get; set; } = true;
    public string? DisplayName { get; set; }
    public int PassportWarnDays { get; set; } = 180;
    public int ResidencePermitWarnDays { get; set; } = 120;
    public int VisaWarnDays { get; set; } = 60;
    public int OtherWarnDays { get; set; } = 90;
    public bool AutomaticBackup { get; set; }
    public string? BackupFolder { get; set; }
    public DateTime? LastBackup { get; set; }
    public DateOnly? ReminderHiddenOn { get; set; }

    // ----- WhatsApp alerts (WhatsApp Business Cloud API) -----
    public bool WhatsAppEnabled { get; set; }
    /// <summary>Phone number ID of the sending business number, from Meta's WhatsApp > API Setup page.</summary>
    public string? WhatsAppPhoneNumberId { get; set; }
    /// <summary>Access token, encrypted for the current Windows user (DPAPI). Never stored in plain text.</summary>
    public string? WhatsAppAccessTokenProtected { get; set; }
    /// <summary>Your own WhatsApp number in international format, for example +49 151 2345678.</summary>
    public string? WhatsAppRecipient { get; set; }
    public string WhatsAppTemplateName { get; set; } = "document_expiry_alert";
    public string WhatsAppTemplateLanguage { get; set; } = "en";
    public string WhatsAppApiVersion { get; set; } = "v24.0";
    /// <summary>Besides the warning window and expiry, also send at 30 and 7 days left.</summary>
    public bool WhatsAppExtraReminders { get; set; } = true;
    /// <summary>Alerts already sent, so the same alert is never sent twice. See WhatsAppAlertPlanner.</summary>
    public List<string> WhatsAppSentKeys { get; set; } = [];
    public string? WhatsAppLastStatus { get; set; }

    public int WarnDaysFor(DocumentType type) => type switch
    {
        DocumentType.Passport => PassportWarnDays,
        DocumentType.ResidencePermit => ResidencePermitWarnDays,
        DocumentType.Visa => VisaWarnDays,
        _ => OtherWarnDays
    };

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public static AppSettings Load(string file)
    {
        try
        {
            if (File.Exists(file))
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(file), Json) ?? new();
        }
        catch (JsonException) { }
        return new AppSettings();
    }

    public void Save(string file) => File.WriteAllText(file, JsonSerializer.Serialize(this, Json));
}
