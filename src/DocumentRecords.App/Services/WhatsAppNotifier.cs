using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Threading;
using DocumentRecords.App.ViewModels;
using DocumentRecords.Core.Models;
using DocumentRecords.Core.Services;

namespace DocumentRecords.App.Services;

/// <summary>Sends WhatsApp alerts for documents that reached a reminder stage. Runs at startup,
/// after changes and every hour while the app is open. Each alert is sent once.</summary>
public sealed class WhatsAppNotifier
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(30) };
    private readonly ShellViewModel _shell;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromHours(1) };

    public WhatsAppNotifier(ShellViewModel shell)
    {
        _shell = shell;
        _timer.Tick += async (_, _) => await _shell.LoadAsync();   // reload also catches a new day
        _timer.Start();
    }

    public event Action? StatusChanged;
    private AppSettings S => _shell.Settings;

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(S.WhatsAppPhoneNumberId) && !string.IsNullOrWhiteSpace(AccessToken) &&
        WhatsAppAlertPlanner.NormalizePhone(S.WhatsAppRecipient).Length >= 8 &&
        !string.IsNullOrWhiteSpace(S.WhatsAppTemplateName);

    // ----- Token, encrypted for this Windows user -----
    public string AccessToken
    {
        get
        {
            if (string.IsNullOrEmpty(S.WhatsAppAccessTokenProtected)) return "";
            try
            {
                var bytes = ProtectedData.Unprotect(Convert.FromBase64String(S.WhatsAppAccessTokenProtected), Entropy,
                    DataProtectionScope.CurrentUser);
                return Encoding.UTF8.GetString(bytes);
            }
            catch { return ""; }   // e.g. settings restored from another PC or user
        }
        set
        {
            var token = (value ?? "").Trim();
            S.WhatsAppAccessTokenProtected = token.Length == 0 ? null : Convert.ToBase64String(
                ProtectedData.Protect(Encoding.UTF8.GetBytes(token), Entropy, DataProtectionScope.CurrentUser));
        }
    }

    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("DocumentRecords.WhatsApp");

    private WhatsAppClient Client() =>
        new(Http, S.WhatsAppApiVersion, S.WhatsAppPhoneNumberId!, AccessToken);

    private string Recipient => WhatsAppAlertPlanner.NormalizePhone(S.WhatsAppRecipient);

    /// <summary>Sends every due alert. Stops at the first failure and tries again on the next check.</summary>
    public async Task CheckAsync()
    {
        if (!S.WhatsAppEnabled || !IsConfigured) return;
        if (!await _gate.WaitAsync(0)) return;
        try
        {
            var today = DateOnly.FromDateTime(DateTime.Today);
            var sent = new HashSet<string>(S.WhatsAppSentKeys);
            var due = WhatsAppAlertPlanner.Plan(_shell.Items.Select(i => i.Record), today, sent, S.WhatsAppExtraReminders);
            if (due.Count == 0) return;
            var client = Client();
            int count = 0;
            foreach (var alert in due)
            {
                try
                {
                    await client.SendTemplateAsync(Recipient, S.WhatsAppTemplateName.Trim(),
                        S.WhatsAppTemplateLanguage.Trim(), alert.TemplateValues(today));
                }
                catch (WhatsAppException ex)
                {
                    SetStatus($"Last alert failed {DateTime.Now:dd MMM, HH:mm}: {ex.Message}");
                    _shell.ShowToast("WhatsApp alert failed. See Settings.");
                    return;
                }
                foreach (var key in alert.AlsoCovers.Append(alert.Key))
                    if (!S.WhatsAppSentKeys.Contains(key)) S.WhatsAppSentKeys.Add(key);
                if (S.WhatsAppSentKeys.Count > 1000) S.WhatsAppSentKeys.RemoveRange(0, S.WhatsAppSentKeys.Count - 1000);
                _shell.SaveSettings();
                count++;
                try
                {
                    await _shell.Repository.AddActivityAsync(alert.Document.Id, ActivityKind.WhatsAppSent,
                        $"WhatsApp alert sent · {ExpiryCalculator.Describe(alert.Document.ExpiryDate, today)}");
                }
                catch { /* activity log is best effort */ }
            }
            SetStatus($"Last alert sent {DateTime.Now:dd MMM yyyy, HH:mm} ({count} document{(count == 1 ? "" : "s")})");
            _shell.ShowToast(count == 1 ? "WhatsApp alert sent" : $"{count} WhatsApp alerts sent");
        }
        catch (Exception ex) { SetStatus($"Last check failed {DateTime.Now:dd MMM, HH:mm}: {ex.Message}"); }
        finally { _gate.Release(); }
    }

    /// <summary>Sends one message with sample values so the setup can be checked.</summary>
    public async Task SendTestAsync()
    {
        if (!IsConfigured) throw new WhatsAppException("Fill in the phone number ID, access token, your number and the template name first.");
        var today = DateOnly.FromDateTime(DateTime.Today);
        var sample = _shell.Items.Select(i => i.Record).Where(r => r.ExpiryDate is not null)
            .OrderBy(r => r.ExpiryDate).FirstOrDefault()
            ?? new DocumentRecord { Type = DocumentType.Passport, DocumentNumber = "AB1234567", HolderName = "Test", ExpiryDate = today.AddDays(30) };
        var values = new WhatsAppAlert(sample, WhatsAppAlertStage.Window, 0, "", []).TemplateValues(today);
        try
        {
            await Client().SendTemplateAsync(Recipient, S.WhatsAppTemplateName.Trim(), S.WhatsAppTemplateLanguage.Trim(), values);
            SetStatus($"Test message sent {DateTime.Now:dd MMM yyyy, HH:mm}");
        }
        catch (WhatsAppException ex)
        {
            SetStatus($"Test failed {DateTime.Now:dd MMM, HH:mm}: {ex.Message}");
            throw;
        }
    }

    private void SetStatus(string text)
    {
        S.WhatsAppLastStatus = text;
        _shell.SaveSettings();
        StatusChanged?.Invoke();
    }
}
