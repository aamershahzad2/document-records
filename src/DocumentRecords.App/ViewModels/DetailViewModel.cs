using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DocumentRecords.App.Services;
using DocumentRecords.Core.Models;
using Microsoft.Win32;

namespace DocumentRecords.App.ViewModels;

public record ActivityRow(string Text, string Date, string BrushKey);

public partial class DetailViewModel : ObservableObject
{
    private readonly ShellViewModel _shell;

    public DetailViewModel(ShellViewModel shell, DocumentItemViewModel item)
    {
        _shell = shell;
        Item = item;
        var days = item.DaysLeft;
        RingValue = item.Status == ExpiryStatus.NoExpiry ? 0 : item.Urgency;
        (RingNumber, RingUnit) = days switch
        {
            null => ("∞", "NO EXPIRY"),
            < 0 => ($"−{-days}", "DAYS"),
            < 1000 => ($"{days}", days == 1 ? "DAY" : "DAYS"),
            _ => ($"{days / 365.25:0.#}", "YEARS")
        };
        var r = item.Record;
        Headline = item.Status switch
        {
            ExpiryStatus.Expired => item.TimeLeft,
            ExpiryStatus.ExpiringSoon => $"Expires in {item.TimeLeft.Replace(" left", "")}",
            ExpiryStatus.Valid => $"Valid · {item.TimeLeft}",
            _ => "Does not expire"
        };
        var warned = $"You are warned {r.ReminderDays} days before expiry.";
        SubText = item.Status switch
        {
            ExpiryStatus.Expired => $"Expired on {r.ExpiryDate:d MMMM yyyy}. You were warned {r.ReminderDays} days before expiry.",
            ExpiryStatus.NoExpiry => "No expiry date is recorded for this document.",
            _ => $"Expires on {r.ExpiryDate:d MMMM yyyy}. {warned}"
        };
        if (item.IsSnoozed) SubText += $" Reminder snoozed until {r.SnoozedUntil:d MMM}.";
        Breadcrumb = $"{item.TypeName} · {item.Country}";
        SubLine = $"{item.Country} · {item.HolderName} · {item.DocumentNumber}";
    }

    public ShellViewModel Shell => _shell;
    public DocumentItemViewModel Item { get; }
    public DocumentRecord Record => Item.Record;
    public double RingValue { get; }
    public string RingNumber { get; }
    public string RingUnit { get; }
    public string Headline { get; }
    public string SubText { get; }
    public string Breadcrumb { get; }
    public string SubLine { get; }
    public bool ShowActions => Item.IsAttention;
    public string Authority => string.IsNullOrWhiteSpace(Record.IssuingAuthority) ? "—" : Record.IssuingAuthority!;
    public string WarnText => $"{Record.ReminderDays} days before expiry";

    [ObservableProperty] private BitmapSource? _scanImage;
    [ObservableProperty] private string _scanInfo = "";
    [ObservableProperty] private bool _scanLoading;
    [ObservableProperty] private IReadOnlyList<ActivityRow> _activity = [];

    private string? ScanPath => Record.ScanFileName is { } n ? _shell.Repository.Paths.ScanPath(n) : null;

    public async Task LoadAsync()
    {
        var acts = await _shell.Repository.GetActivityAsync(Item.Id);
        Activity = acts.Take(8).Select(a => new ActivityRow(a.Text, a.At.ToString("dd MMM yyyy"), a.Kind switch
        {
            ActivityKind.Expired => "DangerBrush",
            ActivityKind.ReminderShown or ActivityKind.Snoozed => "WarnBrush",
            ActivityKind.ScanAttached or ActivityKind.Renewed => "PrimaryBrush",
            ActivityKind.Created => "NeutralBrush",
            _ => "SuccessBrush"
        })).ToList();
        if (Activity.Count == 0)
            Activity = [new ActivityRow("Record created", Record.CreatedAt.ToString("dd MMM yyyy"), "NeutralBrush")];

        if (ScanPath is { } path && File.Exists(path))
        {
            ScanLoading = true;
            var result = await ScanPreview.LoadAsync(path);
            ScanImage = result.Image;
            var name = Record.ScanOriginalName ?? Path.GetFileName(path);
            var pages = result.Pages > 1 ? $" · {result.Pages} pages" : "";
            ScanInfo = $"{name} · {ScanPreview.SizeText(new FileInfo(path).Length)}{pages}";
            ScanLoading = false;
        }
    }

    [RelayCommand] private void Back() => _shell.Navigate("Documents");
    [RelayCommand] private void Edit() => _shell.EditDocumentCommand.Execute(Item);
    [RelayCommand] private Task Delete() => _shell.DeleteDocumentCommand.ExecuteAsync(Item);
    [RelayCommand] private void OpenScan() => _shell.OpenScanCommand.Execute(Item);
    [RelayCommand] private void MarkRenewed() => _shell.RenewDocument(Item);

    [RelayCommand]
    private async Task Snooze()
    {
        await _shell.Repository.SetSnoozeAsync(Item.Id, DateOnly.FromDateTime(DateTime.Today).AddDays(7));
        _shell.ShowToast("Reminder snoozed for 7 days");
        await _shell.ReopenAsync(Item.Id);
    }

    [RelayCommand]
    private void CopyNumber()
    {
        Clipboard.SetText(Record.DocumentNumber);
        _shell.ShowToast("Document number copied");
    }

    [RelayCommand]
    private void SaveScanAs()
    {
        if (ScanPath is not { } path) return;
        var dialog = new SaveFileDialog
        {
            FileName = Record.ScanOriginalName ?? Path.GetFileName(path),
            Filter = "All files (*.*)|*.*"
        };
        if (dialog.ShowDialog() != true) return;
        File.Copy(path, dialog.FileName, overwrite: true);
        _shell.ShowToast("Scan saved");
    }

    [RelayCommand]
    private async Task ReplaceScan()
    {
        var dialog = new OpenFileDialog { Title = "Choose a new scan", Filter = DocumentEditViewModel.ScanFilter };
        if (dialog.ShowDialog() != true) return;
        var old = Record.ScanFileName;
        var copy = Clone(Record);
        copy.ScanFileName = _shell.Repository.ImportScan(dialog.FileName);
        copy.ScanOriginalName = Path.GetFileName(dialog.FileName);
        await _shell.Repository.SaveAsync(copy, "Scan replaced", ActivityKind.ScanAttached);
        _shell.Repository.DeleteScan(old);
        await _shell.ReopenAsync(Item.Id);
    }

    internal static DocumentRecord Clone(DocumentRecord r) => new()
    {
        Id = r.Id, Type = r.Type, Title = r.Title, Country = r.Country, HolderName = r.HolderName,
        DocumentNumber = r.DocumentNumber, IssuingAuthority = r.IssuingAuthority, IssueDate = r.IssueDate,
        ExpiryDate = r.ExpiryDate, ReminderDays = r.ReminderDays, Notes = r.Notes, ScanFileName = r.ScanFileName,
        ScanOriginalName = r.ScanOriginalName, SnoozedUntil = r.SnoozedUntil, CreatedAt = r.CreatedAt, UpdatedAt = r.UpdatedAt
    };
}
