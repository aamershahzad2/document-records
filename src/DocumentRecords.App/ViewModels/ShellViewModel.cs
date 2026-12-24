using System.Diagnostics;
using System.IO;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DocumentRecords.App.Services;
using DocumentRecords.Core.Data;
using DocumentRecords.Core.Models;
using DocumentRecords.Core.Services;

namespace DocumentRecords.App.ViewModels;

public partial class ShellViewModel : ObservableObject
{
    public DocumentRepository Repository { get; }
    public AppSettings Settings { get; }
    public BackupService Backups { get; }

    public DashboardViewModel Dashboard { get; }
    public DocumentsViewModel Documents { get; }
    public RemindersViewModel Reminders { get; }
    public SettingsViewModel SettingsPage { get; }
    public WhatsAppNotifier WhatsApp { get; }

    public ShellViewModel(DocumentRepository repository, AppSettings settings)
    {
        Repository = repository;
        Settings = settings;
        Backups = new BackupService(repository.Paths);
        Dashboard = new DashboardViewModel(this);
        Documents = new DocumentsViewModel(this);
        Reminders = new RemindersViewModel(this);
        WhatsApp = new WhatsAppNotifier(this);
        SettingsPage = new SettingsViewModel(this);
        _currentPage = Dashboard;
        _isDark = ThemeManager.IsDark;
        ThemeManager.ThemeChanged += () => IsDark = ThemeManager.IsDark;
    }

    public IReadOnlyList<DocumentItemViewModel> Items { get; private set; } = [];
    public event Action? DataChanged;

    [ObservableProperty] private object _currentPage;
    [ObservableProperty] private string _currentNav = "Dashboard";
    [ObservableProperty] private int _totalCount;
    [ObservableProperty] private int _attentionCount;
    [ObservableProperty] private DocumentEditViewModel? _editor;
    [ObservableProperty] private ReminderViewModel? _reminder;
    [ObservableProperty] private bool _isDark;
    [ObservableProperty] private string _toast = "";

    public string DataFolderShort => @"%LOCALAPPDATA%" + "\n" + @"\DocumentRecords";
    public string DataFolder => Repository.Paths.Root;

    public async Task LoadAsync()
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var records = await Repository.GetAllAsync();
        Items = records.Select(r => new DocumentItemViewModel(r, today)).ToList();
        try { await Repository.LogExpiriesAsync(today); } catch { /* best effort */ }
        TotalCount = Items.Count;
        AttentionCount = Items.Count(i => i.IsAttention);
        DataChanged?.Invoke();
        _ = WhatsApp.CheckAsync();
    }

    // ----- Navigation -----
    [RelayCommand]
    public void Navigate(string page)
    {
        CurrentNav = page;
        CurrentPage = page switch
        {
            "Documents" => Documents,
            "Reminders" => Reminders,
            "Settings" => SettingsPage,
            _ => Dashboard
        };
        if (CurrentPage == SettingsPage) SettingsPage.RefreshStats();
    }

    public void ShowDocuments(string filter, string? search = null, DocumentType? type = null)
    {
        Documents.TypeFilter = Documents.TypeOptions.First(o => o.Type == type);
        Documents.Filter = filter;
        if (search is not null) Documents.SearchText = search;
        Navigate("Documents");
    }

    [RelayCommand]
    private async Task OpenDocument(DocumentItemViewModel? item)
    {
        if (item is null) return;
        var detail = new DetailViewModel(this, item);
        CurrentNav = "Documents";
        CurrentPage = detail;
        await detail.LoadAsync();
    }

    public async Task ReopenAsync(int id)
    {
        await LoadAsync();
        if (CurrentPage is DetailViewModel)
        {
            var item = Items.FirstOrDefault(i => i.Id == id);
            if (item is null) Navigate("Documents");
            else await OpenDocument(item);
        }
    }

    // ----- Editing -----
    [RelayCommand]
    private void AddDocument() => Editor = new DocumentEditViewModel(this, new DocumentRecord(), EditMode.Add);

    [RelayCommand]
    private void EditDocument(DocumentItemViewModel? item)
    {
        if (item is not null) Editor = new DocumentEditViewModel(this, item.Record, EditMode.Edit);
    }

    public void RenewDocument(DocumentItemViewModel item) =>
        Editor = new DocumentEditViewModel(this, item.Record, EditMode.Renew);

    public async Task EditorClosedAsync(int? savedId)
    {
        Editor = null;
        if (savedId is null) return;
        await LoadAsync();
        if (CurrentPage is DetailViewModel d && d.Item.Id == savedId) await ReopenAsync(savedId.Value);
    }

    [RelayCommand]
    private async Task DeleteDocument(DocumentItemViewModel? item)
    {
        if (item is null) return;
        var answer = MessageBox.Show(Application.Current.MainWindow,
            $"Delete {item.TypeName} {item.DocumentNumber} of {item.HolderName}?" +
            (item.HasScan ? "\nThe attached scan is deleted too." : "") + "\n\nThis cannot be undone.",
            "Delete document", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
        if (answer != MessageBoxResult.Yes) return;
        await Repository.DeleteAsync(item.Record);
        if (CurrentPage is DetailViewModel) Navigate("Documents");
        await LoadAsync();
        ShowToast("Document deleted");
    }

    [RelayCommand]
    private void OpenScan(DocumentItemViewModel? item)
    {
        if (item?.Record.ScanFileName is { } name) OpenPath(Repository.Paths.ScanPath(name));
    }

    // ----- Reminder popup -----
    public void ShowStartupReminderIfNeeded()
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        if (!Settings.StartupReminder || Settings.ReminderHiddenOn == today) return;
        var due = Items.Where(i => i.NeedsReminder).ToList();
        if (due.Count == 0) return;
        Reminder = new ReminderViewModel(this, due);
        _ = LogReminderShownAsync(due);
    }

    private async Task LogReminderShownAsync(IEnumerable<DocumentItemViewModel> due)
    {
        try
        {
            foreach (var d in due)
                await Repository.AddActivityAsync(d.Id, Core.Models.ActivityKind.ReminderShown, "Startup reminder shown");
        }
        catch { /* activity log is best effort */ }
    }

    [RelayCommand]
    private void ShowReminderNow()
    {
        var due = Items.Where(i => i.IsAttention).ToList();
        if (due.Count == 0) { Navigate("Reminders"); return; }
        Reminder = new ReminderViewModel(this, due);
    }

    public void CloseReminder(bool hideToday)
    {
        if (hideToday)
        {
            Settings.ReminderHiddenOn = DateOnly.FromDateTime(DateTime.Today);
            SaveSettings();
        }
        Reminder = null;
    }

    // ----- Data folder and backup -----
    [RelayCommand]
    private void OpenDataFolder() => OpenPath(Repository.Paths.Root);

    [RelayCommand]
    public void BackupNow()
    {
        try
        {
            var folder = Settings.BackupFolder ?? Repository.Paths.DefaultBackupFolder;
            var zip = Backups.Backup(folder);
            Settings.LastBackup = DateTime.Now;
            SaveSettings();
            SettingsPage.RefreshStats();
            ShowToast($"Backup saved to {Path.GetFileName(zip)}");
            Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{zip}\"") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show(Application.Current.MainWindow, ex.Message, "Backup failed", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    public void RunAutomaticBackupIfDue()
    {
        if (!Settings.AutomaticBackup || !BackupService.IsDue(Settings.LastBackup, DateTime.Now)) return;
        try
        {
            Backups.Backup(Settings.BackupFolder ?? Repository.Paths.DefaultBackupFolder);
            Settings.LastBackup = DateTime.Now;
            SaveSettings();
        }
        catch { /* try again next start */ }
    }

    // ----- Theme -----
    [RelayCommand]
    private void SetTheme(string mode)
    {
        Settings.Theme = Enum.Parse<AppTheme>(mode);
        ApplyTheme();
    }

    public void ApplyTheme()
    {
        ThemeManager.Apply(Settings.Theme, Settings.Accent);
        SaveSettings();
        // Pages use converters for status colours: re-create the views so they pick up the new theme.
        // The layout pass in between is needed, because WPF keeps the old view if the content is back before it runs.
        var (page, editor, reminder) = (CurrentPage, Editor, Reminder);
        (CurrentPage, Editor, Reminder) = (new object(), null, null);
        Application.Current.MainWindow?.UpdateLayout();
        (CurrentPage, Editor, Reminder) = (page, editor, reminder);
        SettingsPage.NotifyTheme();
    }

    public void SaveSettings() => Settings.Save(Repository.Paths.SettingsFile);

    public void ShowToast(string text)
    {
        Toast = text;
        var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        timer.Tick += (_, _) => { if (Toast == text) Toast = ""; timer.Stop(); };
        timer.Start();
    }

    public static void OpenPath(string path)
    {
        if (!File.Exists(path) && !Directory.Exists(path))
        {
            MessageBox.Show($"File not found:\n{path}", "Open", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
    }
}
