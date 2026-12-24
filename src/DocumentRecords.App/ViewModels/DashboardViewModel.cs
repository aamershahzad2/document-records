using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DocumentRecords.App.Controls;
using DocumentRecords.App.Services;
using DocumentRecords.Core.Models;

namespace DocumentRecords.App.ViewModels;

public record TypeRow(DocumentType Type, string Name, int Count, double Fraction);

public partial class DashboardViewModel : ObservableObject
{
    private readonly ShellViewModel _shell;
    private bool _bannerDismissed;

    public DashboardViewModel(ShellViewModel shell)
    {
        _shell = shell;
        shell.DataChanged += Refresh;
        ThemeManager.ThemeChanged += Refresh;   // timeline dot colours come from the theme
    }

    public ShellViewModel Shell => _shell;

    [ObservableProperty] private string _greeting = "";
    [ObservableProperty] private string _dateText = "";
    [ObservableProperty] private bool _showBanner;
    [ObservableProperty] private ExpiryStatus _bannerStatus;
    [ObservableProperty] private string _bannerTitle = "";
    [ObservableProperty] private string _bannerText = "";
    [ObservableProperty] private int _total;
    [ObservableProperty] private int _expired;
    [ObservableProperty] private int _soon;
    [ObservableProperty] private int _valid;
    [ObservableProperty] private int _noExpiry;
    [ObservableProperty] private string _holdersText = "";
    [ObservableProperty] private string _scansText = "";
    [ObservableProperty] private double _expiredFraction;
    [ObservableProperty] private double _soonFraction;
    [ObservableProperty] private double _validFraction;
    [ObservableProperty] private string _validNote = "";
    [ObservableProperty] private int _rangeMonths = 12;
    [ObservableProperty] private IReadOnlyList<TimelinePoint> _timeline = [];
    [ObservableProperty] private IReadOnlyList<DocumentItemViewModel> _upcoming = [];
    [ObservableProperty] private IReadOnlyList<TypeRow> _types = [];
    [ObservableProperty] private bool _isEmpty;

    partial void OnRangeMonthsChanged(int value) => Refresh();

    public void Refresh()
    {
        var items = _shell.Items;
        var now = DateTime.Now;
        var part = now.Hour < 12 ? "Good morning" : now.Hour < 18 ? "Good afternoon" : "Good evening";
        var name = _shell.Settings.DisplayName;
        Greeting = string.IsNullOrWhiteSpace(name) ? part : $"{part}, {name.Trim().Split(' ')[0]}";
        DateText = now.ToString("dddd, d MMMM yyyy");

        Total = items.Count;
        IsEmpty = Total == 0;
        Expired = items.Count(i => i.Status == ExpiryStatus.Expired);
        Soon = items.Count(i => i.Status == ExpiryStatus.ExpiringSoon);
        Valid = items.Count(i => i.Status == ExpiryStatus.Valid);
        NoExpiry = items.Count(i => i.Status == ExpiryStatus.NoExpiry);
        var holders = items.Select(i => i.HolderName.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count();
        var scans = items.Count(i => i.HasScan);
        HoldersText = holders == 1 ? "1 holder" : $"{holders} holders";
        ScansText = scans == 1 ? "1 scan" : $"{scans} scans";
        double t = Math.Max(1, Total);
        ExpiredFraction = Expired / t;
        SoonFraction = Soon / t;
        ValidFraction = Valid / t;
        ValidNote = NoExpiry > 0 ? $"+{NoExpiry} without expiry" : "";

        // Banner about the reminders that are not snoozed.
        var due = items.Where(i => i.NeedsReminder).ToList();
        int dueExpired = due.Count(i => i.Status == ExpiryStatus.Expired), dueSoon = due.Count - dueExpired;
        ShowBanner = due.Count > 0 && !_bannerDismissed;
        BannerStatus = dueExpired > 0 ? ExpiryStatus.Expired : ExpiryStatus.ExpiringSoon;
        BannerTitle = (dueExpired, dueSoon) switch
        {
            (> 0, > 0) => $"{Plural(dueExpired, "document has", "documents have")} expired and {dueSoon} {(dueSoon == 1 ? "expires" : "expire")} soon",
            (> 0, _) => $"{Plural(dueExpired, "document has", "documents have")} expired",
            _ => $"{Plural(dueSoon, "document expires", "documents expire")} soon"
        };
        var first = due.OrderBy(i => i.SortExpiry).FirstOrDefault();
        if (first is not null)
        {
            var who = first.HolderName.Equals(_shell.Settings.DisplayName?.Trim(), StringComparison.OrdinalIgnoreCase)
                ? "Your" : $"{first.HolderName}'s";
            var typeName = first.TypeName == first.Type.ToDisplay()
                ? first.TypeName.ToLowerInvariant().Replace("id card", "ID card")
                : first.TypeName;
            var what = $"{who} {DocumentItemViewModel.CountryAdjective(first.Country)} {typeName}";
            BannerText = first.Status == ExpiryStatus.Expired
                ? $"{what} {first.TimeLeft.ToLowerInvariant()}. Start the renewal now to avoid travel problems."
                : $"{what} expires on {first.ExpiryText} ({first.TimeLeft}). Plan the renewal now.";
        }

        // Upcoming: everything expired, plus what expires inside the chosen range.
        var today = DateOnly.FromDateTime(DateTime.Today);
        var end = today.AddMonths(RangeMonths);
        Upcoming = items.Where(i => i.Record.ExpiryDate is { } d && (d < today || d <= end))
            .OrderBy(i => i.SortExpiry).ToList();
        Timeline = Upcoming.Select(i => new TimelinePoint(i.Record.ExpiryDate!.Value, ShortLabel(i),
            ThemeManager.Brush(i.Status switch
            {
                ExpiryStatus.Expired => "DangerBrush",
                ExpiryStatus.ExpiringSoon => "WarnBrush",
                _ => "SuccessBrush"
            }))).ToList();

        var max = Math.Max(1, items.GroupBy(i => i.Type).Select(g => g.Count()).DefaultIfEmpty(0).Max());
        Types = Enum.GetValues<DocumentType>()
            .Select(type => (type, count: items.Count(i => i.Type == type)))
            .Select(x => new TypeRow(x.type, TypePlural(x.type), x.count, x.count / (double)max))
            .ToList();
    }

    private static string ShortLabel(DocumentItemViewModel i) => i.Type switch
    {
        DocumentType.NationalIdCard when i.Country.Equals("Pakistan", StringComparison.OrdinalIgnoreCase) => "CNIC",
        DocumentType.ResidencePermit => "eAT",
        DocumentType.DrivingLicence => "Licence",
        DocumentType.NationalIdCard => "ID card",
        _ => i.TypeName.Split(' ')[0]
    };

    private static string TypePlural(DocumentType t) => t switch
    {
        DocumentType.Passport => "Passports",
        DocumentType.NationalIdCard => "ID cards",
        DocumentType.ResidencePermit => "Residence permits",
        DocumentType.Visa => "Visas",
        DocumentType.DrivingLicence => "Licences",
        _ => "Other"
    };

    private static string Plural(int n, string one, string many) => $"{n} {(n == 1 ? one : many)}";

    [RelayCommand]
    private void DismissBanner() { _bannerDismissed = true; ShowBanner = false; }

    [RelayCommand]
    private void Review() => _shell.ShowDocuments("Attention");

    [RelayCommand]
    private void ShowStatus(string filter) => _shell.ShowDocuments(filter);

    [RelayCommand]
    private void ShowType(TypeRow row) => _shell.ShowDocuments("All", type: row.Type);
}
