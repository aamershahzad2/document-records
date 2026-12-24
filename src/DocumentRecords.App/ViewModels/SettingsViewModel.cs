using System.Diagnostics;
using System.IO;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DocumentRecords.App.Services;
using DocumentRecords.Core.Models;
using Microsoft.Win32;

namespace DocumentRecords.App.ViewModels;

public partial class SettingsViewModel : ObservableObject
{
    private readonly ShellViewModel _shell;
    private AppSettings S => _shell.Settings;

    public SettingsViewModel(ShellViewModel shell)
    {
        _shell = shell;
        _shell.WhatsApp.StatusChanged += () => OnPropertyChanged(nameof(WhatsAppStatus));
    }

    public ShellViewModel Shell => _shell;
    public IReadOnlyList<string> Accents => ThemeManager.Accents;
    public string DataFolder => _shell.Repository.Paths.Root;
    public string BackupFolder => S.BackupFolder ?? _shell.Repository.Paths.DefaultBackupFolder;
    public string Version => $"Document Records {typeof(App).Assembly.GetName().Version?.ToString(3)} · .NET {Environment.Version.Major} · Windows 10/11";

    public string Theme
    {
        get => S.Theme.ToString();
        set { S.Theme = Enum.Parse<AppTheme>(value); _shell.ApplyTheme(); Saved(); }
    }

    public string Accent
    {
        get => S.Accent;
        set { S.Accent = value; _shell.ApplyTheme(); Saved(); }
    }

    public void NotifyTheme()
    {
        OnPropertyChanged(nameof(Theme));
        OnPropertyChanged(nameof(Accent));
    }

    public bool CompactRows
    {
        get => S.CompactRows;
        set { S.CompactRows = value; _shell.Documents.NotifyCompact(); Saved(); }
    }

    public string DisplayName
    {
        get => S.DisplayName ?? "";
        set { S.DisplayName = value; _shell.Dashboard.Refresh(); Saved(); }
    }

    public bool StartupReminder
    {
        get => S.StartupReminder;
        set { S.StartupReminder = value; Saved(); }
    }

    public bool StartWithWindows
    {
        get => StartupRegistration.IsEnabled();
        set { StartupRegistration.Set(value); OnPropertyChanged(); ShowSaved(); }
    }

    public int PassportDays { get => S.PassportWarnDays; set { S.PassportWarnDays = Clamp(value); Saved(); } }
    public int ResidenceDays { get => S.ResidencePermitWarnDays; set { S.ResidencePermitWarnDays = Clamp(value); Saved(); } }
    public int VisaDays { get => S.VisaWarnDays; set { S.VisaWarnDays = Clamp(value); Saved(); } }
    public int OtherDays { get => S.OtherWarnDays; set { S.OtherWarnDays = Clamp(value); Saved(); } }

    public bool AutomaticBackup
    {
        get => S.AutomaticBackup;
        set { S.AutomaticBackup = value; Saved(); if (value) _shell.RunAutomaticBackupIfDue(); RefreshStats(); }
    }

    // ----- WhatsApp alerts -----
    public bool WhatsAppEnabled
    {
        get => S.WhatsAppEnabled;
        set { S.WhatsAppEnabled = value; Saved(); if (value) _ = _shell.WhatsApp.CheckAsync(); }
    }

    public string WhatsAppPhoneNumberId
    {
        get => S.WhatsAppPhoneNumberId ?? "";
        set { S.WhatsAppPhoneNumberId = value.Trim(); Saved(); }
    }

    public string WhatsAppRecipient
    {
        get => S.WhatsAppRecipient ?? "";
        set { S.WhatsAppRecipient = value.Trim(); Saved(); }
    }

    public string WhatsAppTemplateName
    {
        get => S.WhatsAppTemplateName;
        set { S.WhatsAppTemplateName = value.Trim(); Saved(); }
    }

    public string WhatsAppTemplateLanguage
    {
        get => S.WhatsAppTemplateLanguage;
        set { S.WhatsAppTemplateLanguage = string.IsNullOrWhiteSpace(value) ? "en" : value.Trim(); Saved(); }
    }

    public bool WhatsAppExtraReminders
    {
        get => S.WhatsAppExtraReminders;
        set { S.WhatsAppExtraReminders = value; Saved(); }
    }

    /// <summary>The token is set from the view's PasswordBox; it is stored encrypted.</summary>
    public string WhatsAppAccessToken
    {
        get => _shell.WhatsApp.AccessToken;
        set
        {
            if (value == _shell.WhatsApp.AccessToken) return;
            _shell.WhatsApp.AccessToken = value;
            Saved();
        }
    }

    public string WhatsAppStatus => S.WhatsAppLastStatus ?? "Not used yet";

    public string WhatsAppTemplateHelp =>
        "Reminder: your {{1}} ({{2}}) for {{3}} expires on {{4}}. {{5}}.";

    [ObservableProperty] private bool _isSendingTest;

    [RelayCommand]
    private async Task SendWhatsAppTest()
    {
        IsSendingTest = true;
        try
        {
            await _shell.WhatsApp.SendTestAsync();
            _shell.ShowToast("Test message sent. Check WhatsApp.");
        }
        catch (Exception ex)
        {
            MessageBox.Show(Application.Current.MainWindow, ex.Message, "WhatsApp test failed",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally { IsSendingTest = false; OnPropertyChanged(nameof(WhatsAppStatus)); }
    }

    [RelayCommand]
    private void CopyWhatsAppTemplate()
    {
        Clipboard.SetText(WhatsAppTemplateHelp);
        _shell.ShowToast("Template text copied");
    }

    [RelayCommand]
    private void OpenWhatsAppSetupPage() =>
        Process.Start(new ProcessStartInfo("https://business.facebook.com/latest/whatsapp_manager/message_templates") { UseShellExecute = true });

    [ObservableProperty] private string _documentsCount = "0";
    [ObservableProperty] private string _scansCount = "0";
    [ObservableProperty] private string _scansSize = "";
    [ObservableProperty] private string _databaseSize = "";
    [ObservableProperty] private string _lastBackupText = "";
    [ObservableProperty] private bool _savedVisible;

    private static int Clamp(int v) => Math.Clamp(v, 0, 3650);

    private void Saved([System.Runtime.CompilerServices.CallerMemberName] string? prop = null)
    {
        _shell.SaveSettings();
        OnPropertyChanged(prop);
        ShowSaved();
    }

    private void ShowSaved()
    {
        SavedVisible = true;
        var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(2.5) };
        timer.Tick += (_, _) => { SavedVisible = false; timer.Stop(); };
        timer.Start();
    }

    public void RefreshStats()
    {
        var paths = _shell.Repository.Paths;
        DocumentsCount = _shell.Items.Count.ToString();
        var scans = Directory.Exists(paths.ScansFolder) ? new DirectoryInfo(paths.ScansFolder).GetFiles() : [];
        ScansCount = scans.Length.ToString();
        ScansSize = "Scans · " + ScanPreview.SizeText(scans.Sum(f => f.Length));
        DatabaseSize = File.Exists(paths.DatabaseFile) ? ScanPreview.SizeText(new FileInfo(paths.DatabaseFile).Length) : "0 KB";
        LastBackupText = S.LastBackup is { } b
            ? $"Last backup {b:d MMM yyyy, HH:mm} · {BackupFolder}"
            : $"No backup yet · backups go to {BackupFolder}";
        OnPropertyChanged(nameof(BackupFolder));
    }

    [RelayCommand] private void SetTheme(string mode) => Theme = mode;
    [RelayCommand] private void SetAccent(string hex) => Accent = hex;

    [RelayCommand]
    private void Step(string arg)
    {
        var parts = arg.Split(':');
        var delta = int.Parse(parts[1]);
        switch (parts[0])
        {
            case "Passport": PassportDays += delta; break;
            case "Residence": ResidenceDays += delta; break;
            case "Visa": VisaDays += delta; break;
            default: OtherDays += delta; break;
        }
    }

    [RelayCommand]
    private void CopyPath()
    {
        Clipboard.SetText(DataFolder);
        _shell.ShowToast("Path copied");
    }

    [RelayCommand]
    private void ChooseBackupFolder()
    {
        var dialog = new OpenFolderDialog { Title = "Choose where backups are saved", InitialDirectory = BackupFolder };
        if (dialog.ShowDialog() != true) return;
        S.BackupFolder = dialog.FolderName;
        _shell.SaveSettings();
        RefreshStats();
        ShowSaved();
    }

    [RelayCommand]
    private async Task Restore()
    {
        var dialog = new OpenFileDialog
        {
            Title = "Choose a Document Records backup",
            Filter = "Backups (*.zip)|*.zip",
            InitialDirectory = Directory.Exists(BackupFolder) ? BackupFolder : null
        };
        if (dialog.ShowDialog() != true) return;
        var answer = MessageBox.Show(Application.Current.MainWindow,
            "Replace all current documents and scans with this backup?\n\nA safety copy of your current data is saved first.",
            "Restore backup", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
        if (answer != MessageBoxResult.Yes) return;
        try
        {
            var safety = _shell.Backups.Restore(dialog.FileName);
            _shell.Repository.EnsureSchema();
            var restored = AppSettings.Load(_shell.Repository.Paths.SettingsFile);
            CopySettings(restored, S);
            OnPropertyChanged(string.Empty);
            _shell.ApplyTheme();
            await _shell.LoadAsync();
            RefreshStats();
            MessageBox.Show(Application.Current.MainWindow, $"Backup restored.\n\nYour previous data was saved to:\n{safety}",
                "Restore backup", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(Application.Current.MainWindow, ex.Message, "Restore failed", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private static void CopySettings(AppSettings from, AppSettings to)
    {
        foreach (var p in typeof(AppSettings).GetProperties().Where(p => p.CanWrite))
            p.SetValue(to, p.GetValue(from));
    }

    [RelayCommand]
    private void OpenBackupFolder()
    {
        Directory.CreateDirectory(BackupFolder);
        ShellViewModel.OpenPath(BackupFolder);
    }
}

/// <summary>Start with Windows via the current user's Run key.</summary>
public static class StartupRegistration
{
    private const string Key = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string Name = "DocumentRecords";

    public static bool IsEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(Key);
        return key?.GetValue(Name) is string;
    }

    public static void Set(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(Key);
        if (enabled) key.SetValue(Name, $"\"{Environment.ProcessPath}\"");
        else key.DeleteValue(Name, throwOnMissingValue: false);
    }
}
