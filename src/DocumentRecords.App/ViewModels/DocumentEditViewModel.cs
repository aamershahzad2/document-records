using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DocumentRecords.App.Services;
using DocumentRecords.Core.Models;
using DocumentRecords.Core.Services;
using Microsoft.Win32;

namespace DocumentRecords.App.ViewModels;

public enum EditMode { Add, Edit, Renew }

public record TypeChoice(DocumentType Type, string Name);

public enum ReadState { None, Reading, Filled, NothingFound }

public partial class DocumentEditViewModel : ObservableObject
{
    public const string ScanFilter =
        "Scans (*.pdf;*.jpg;*.jpeg;*.png;*.bmp;*.tif;*.tiff)|*.pdf;*.jpg;*.jpeg;*.png;*.bmp;*.tif;*.tiff|All files (*.*)|*.*";

    private readonly ShellViewModel _shell;
    private readonly DocumentRecord _original;
    private string? _pendingScan;
    private bool _scanRemoved;
    private bool _warnTouched;

    public DocumentEditViewModel(ShellViewModel shell, DocumentRecord record, EditMode mode)
    {
        _shell = shell;
        _original = record;
        Mode = mode;
        _type = record.Type;
        _title = record.Title ?? "";
        _country = string.IsNullOrEmpty(record.Country) ? "Pakistan" : record.Country;
        _holderName = string.IsNullOrEmpty(record.HolderName) ? shell.Settings.DisplayName ?? "" : record.HolderName;
        _documentNumber = record.DocumentNumber;
        _issuingAuthority = record.IssuingAuthority ?? "";
        _issueDate = mode == EditMode.Renew ? null : record.IssueDate?.ToDateTime(TimeOnly.MinValue);
        _expiryDate = mode == EditMode.Renew ? null : record.ExpiryDate?.ToDateTime(TimeOnly.MinValue);
        _warnDays = mode == EditMode.Add ? shell.Settings.WarnDaysFor(record.Type) : record.ReminderDays;
        _notes = record.Notes ?? "";
        _warnTouched = mode != EditMode.Add;
        if (record.ScanFileName is { } f)
        {
            var path = shell.Repository.Paths.ScanPath(f);
            _scanName = record.ScanOriginalName ?? f;
            _scanInfo = File.Exists(path)
                ? $"{ScanPreview.SizeText(new FileInfo(path).Length)} · added {record.UpdatedAt:dd MMM yyyy}"
                : "File missing";
            _ = LoadThumbAsync(path);
        }
    }

    public ShellViewModel Shell => _shell;
    public EditMode Mode { get; }
    public string Heading => Mode switch { EditMode.Add => "Add document", EditMode.Renew => "Renew document", _ => "Edit document" };
    public string SubHeading => Mode == EditMode.Add
        ? "Record a passport, ID card or other document"
        : $"{_original.DisplayType} · {_original.Country}" + (Mode == EditMode.Renew ? " · enter the new dates" : "");
    public string SaveText => Mode == EditMode.Add ? "Add document" : Mode == EditMode.Renew ? "Save renewal" : "Save changes";
    public string LastEdited => Mode == EditMode.Add ? "" : $"Last edited {_original.UpdatedAt:d MMM yyyy}";

    public IReadOnlyList<TypeChoice> TypeChoices { get; } =
    [
        new(DocumentType.Passport, "Passport"), new(DocumentType.NationalIdCard, "ID card"),
        new(DocumentType.ResidencePermit, "Residence permit"), new(DocumentType.Visa, "Visa"),
        new(DocumentType.DrivingLicence, "Driving licence"), new(DocumentType.Other, "Other")
    ];

    public IReadOnlyList<string> Countries { get; } =
        ["Pakistan", "Germany", "United Kingdom", "United Arab Emirates", "Saudi Arabia", "European Union", "Other"];

    public int[] Presets { get; } = [30, 60, 90, 120, 180];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsOther), nameof(Hint), nameof(NumberCheck), nameof(NumberOk), nameof(NumberWarn), nameof(NumberWarnText), nameof(SuggestedText))]
    private DocumentType _type;

    [ObservableProperty] private string _title;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Hint), nameof(NumberCheck), nameof(NumberOk), nameof(NumberWarn), nameof(NumberWarnText))]
    private string _country;

    [ObservableProperty] private string _holderName;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NumberCheck), nameof(NumberOk), nameof(NumberWarn))]
    private string _documentNumber;

    [ObservableProperty] private string _issuingAuthority;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ExpiryPill), nameof(ExpiryStatus))]
    private DateTime? _issueDate;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ExpiryPill), nameof(ExpiryStatus))]
    private DateTime? _expiryDate;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(WarnText), nameof(ExpiryStatus))]
    private int _warnDays;

    [ObservableProperty] private string _notes;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasScan))]
    private string? _scanName;

    [ObservableProperty] private string _scanInfo = "";
    [ObservableProperty] private System.Windows.Media.ImageSource? _scanThumb;
    [ObservableProperty] private string _error = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowReadPrompt), nameof(IsReading), nameof(ReadFilled), nameof(ReadNothing))]
    private ReadState _readState;

    [ObservableProperty] private string _readMessage = "";
    [ObservableProperty] private string _readText = "";

    public bool ShowReadPrompt => ReadState == ReadState.None;
    public bool IsReading => ReadState == ReadState.Reading;
    public bool ReadFilled => ReadState == ReadState.Filled;
    public bool ReadNothing => ReadState == ReadState.NothingFound;
    public bool CanUndoRead => _beforeRead is not null;

    private record FormSnapshot(DocumentType Type, string Country, string HolderName, string DocumentNumber, string IssuingAuthority,
        DateTime? IssueDate, DateTime? ExpiryDate);
    private FormSnapshot? _beforeRead;

    public bool IsOther => Type == DocumentType.Other;
    public bool HasScan => !string.IsNullOrEmpty(ScanName);
    public string? Hint => Type == DocumentType.NationalIdCard && Country.Trim().Equals("Pakistan", StringComparison.OrdinalIgnoreCase)
        ? "Pakistan ID: CNIC / NICOP (format 12345-1234567-1)"
        : DocumentTypeNames.LocalName(Type, Country) is { } n ? $"{Country.Trim()}: {n}" : null;
    public string WarnText => $"{WarnDays} days before";
    public string SuggestedText => $"Suggested for {Type switch
    {
        DocumentType.Passport => "passports",
        DocumentType.NationalIdCard => "ID cards",
        DocumentType.ResidencePermit => "residence permits",
        DocumentType.Visa => "visas",
        DocumentType.DrivingLicence => "licences",
        _ => "other documents"
    }}: {_shell.Settings.WarnDaysFor(Type)}d";

    public bool? NumberCheck => NumberFormats.Check(Type, Country, DocumentNumber);
    public bool NumberOk => NumberCheck == true;
    public bool NumberWarn => NumberCheck == false;
    public string NumberWarnText => NumberFormats.For(Type, Country) is { } r ? $"Expected format: {r.Description}" : "";

    private DateOnly? Expiry => ExpiryDate is { } e ? DateOnly.FromDateTime(e) : null;
    public string ExpiryPill
    {
        get
        {
            var today = DateOnly.FromDateTime(DateTime.Today);
            var days = ExpiryCalculator.DaysLeft(Expiry, today);
            return days switch
            {
                null => "",
                < 0 => "Expired",
                < 365 => $"{days} days",
                _ => ExpiryCalculator.LongDuration(Expiry!.Value, today)
            };
        }
    }
    public ExpiryStatus ExpiryStatus => ExpiryCalculator.GetStatus(Expiry, DateOnly.FromDateTime(DateTime.Today), WarnDays);

    partial void OnTypeChanged(DocumentType value)
    {
        if (!_warnTouched) { WarnDays = _shell.Settings.WarnDaysFor(value); _warnTouched = false; }
    }

    partial void OnWarnDaysChanged(int value)
    {
        if (value != _shell.Settings.WarnDaysFor(Type)) _warnTouched = true;
    }

    [RelayCommand] private void SetPreset(string days) { WarnDays = int.Parse(days); _warnTouched = true; }

    [RelayCommand]
    private void ChooseScan()
    {
        var dialog = new OpenFileDialog { Title = "Choose a scan or photo of the document", Filter = ScanFilter };
        if (dialog.ShowDialog() == true) UseScanFile(dialog.FileName);
    }

    public void UseScanFile(string path)
    {
        if (!File.Exists(path)) return;
        _pendingScan = path;
        _scanRemoved = false;
        ScanName = Path.GetFileName(path);
        ScanInfo = $"{ScanPreview.SizeText(new FileInfo(path).Length)} · not saved yet";
        _ = LoadThumbAsync(path);
        // New documents and renewals are filled in from the photo straight away; edits only on request.
        if (Mode != EditMode.Edit) _ = ReadDetailsAsync(path);
    }

    /// <summary>"Fill in from a photo": attach it as the scan if there is none yet, and read the details from it.</summary>
    [RelayCommand]
    private async Task FillFromPhoto()
    {
        var dialog = new OpenFileDialog { Title = "Choose a photo or scan of the passport or ID card", Filter = ScanFilter };
        if (dialog.ShowDialog() == true) await FillFromFileAsync(dialog.FileName);
    }

    public async Task FillFromFileAsync(string path)
    {
        if (!File.Exists(path)) return;
        if (!HasScan)
        {
            _pendingScan = path;
            _scanRemoved = false;
            ScanName = Path.GetFileName(path);
            ScanInfo = $"{ScanPreview.SizeText(new FileInfo(path).Length)} · not saved yet";
            _ = LoadThumbAsync(path);
        }
        await ReadDetailsAsync(path);
    }

    /// <summary>Reads the details from the scan that is already attached.</summary>
    [RelayCommand]
    private Task ReadScan()
    {
        var path = _pendingScan ?? (_original.ScanFileName is { } n && !_scanRemoved ? _shell.Repository.Paths.ScanPath(n) : null);
        return path is null ? Task.CompletedTask : ReadDetailsAsync(path);
    }

    private async Task ReadDetailsAsync(string path)
    {
        if (ReadState == ReadState.Reading) return;
        ReadState = ReadState.Reading;
        ReadMessage = "Reading the text in the photo…";
        var outcome = await OcrReader.ReadAsync(path);
        ReadText = outcome.Text;
        var f = outcome.Fields;

        var before = new FormSnapshot(Type, Country, HolderName, DocumentNumber, IssuingAuthority, IssueDate, ExpiryDate);
        var filled = new List<string>();
        var renew = Mode == EditMode.Renew;
        if (!renew && f.Type is { } t && t != Type) { Type = t; filled.Add("type"); }
        if (!renew && f.Country is { } c && !c.Equals(Country, StringComparison.OrdinalIgnoreCase)) { Country = c; filled.Add("country"); }
        if (f.HolderName is { } h && h != HolderName) { HolderName = h; filled.Add("name"); }
        if (f.DocumentNumber is { } num && num != DocumentNumber) { DocumentNumber = num; filled.Add("document number"); }
        if (f.IssuingAuthority is { } a && a != IssuingAuthority) { IssuingAuthority = a; filled.Add("issuing authority"); }
        if (f.IssueDate is { } i && i.ToDateTime(TimeOnly.MinValue) != IssueDate) { IssueDate = i.ToDateTime(TimeOnly.MinValue); filled.Add("issue date"); }
        if (f.ExpiryDate is { } e && e.ToDateTime(TimeOnly.MinValue) != ExpiryDate) { ExpiryDate = e.ToDateTime(TimeOnly.MinValue); filled.Add("expiry date"); }

        if (filled.Count > 0)
        {
            _beforeRead = before;
            OnPropertyChanged(nameof(CanUndoRead));
            var list = filled.Count == 1 ? filled[0] : string.Join(", ", filled.Take(filled.Count - 1)) + " and " + filled[^1];
            ReadMessage = $"Filled in {list} from the photo{(f.FromMrz ? " (checked against the machine-readable lines)" : "")}. Please check them before saving.";
            ReadState = ReadState.Filled;
        }
        else if (outcome.Problem is { } problem)
        {
            ReadMessage = problem;
            ReadState = ReadState.NothingFound;
        }
        else if (f.Count > 0)
        {
            ReadMessage = "The photo matches what's already in the form.";
            ReadState = ReadState.Filled;
        }
        else
        {
            ReadMessage = outcome.Text.Length == 0
                ? "No text was found in this photo. Try a sharp, straight photo in good light."
                : "No document details were recognised. For passports and German ID cards, make sure the lines with <<< are in the photo; for a CNIC, use the front side.";
            ReadState = ReadState.NothingFound;
        }
    }

    [RelayCommand]
    private void UndoRead()
    {
        if (_beforeRead is not { } b) return;
        Type = b.Type;
        Country = b.Country;
        HolderName = b.HolderName;
        DocumentNumber = b.DocumentNumber;
        IssuingAuthority = b.IssuingAuthority;
        IssueDate = b.IssueDate;
        ExpiryDate = b.ExpiryDate;
        _beforeRead = null;
        OnPropertyChanged(nameof(CanUndoRead));
        ReadState = ReadState.None;
    }

    [RelayCommand] private void DismissRead() { ReadState = ReadState.None; ShowText = false; }

    [ObservableProperty] private bool _showText;

    [RelayCommand] private void ShowReadText() => ShowText = !ShowText;

    private async Task LoadThumbAsync(string path) => ScanThumb = (await ScanPreview.LoadAsync(path, 160)).Image;

    [RelayCommand]
    private void RemoveScan()
    {
        _pendingScan = null;
        _scanRemoved = true;
        ScanName = null;
        ScanThumb = null;
    }

    [RelayCommand]
    private void ViewScan()
    {
        var path = _pendingScan ?? (_original.ScanFileName is { } n ? _shell.Repository.Paths.ScanPath(n) : null);
        if (path is not null) ShellViewModel.OpenPath(path);
    }

    [RelayCommand] private Task Cancel() => _shell.EditorClosedAsync(null);

    [RelayCommand]
    private async Task Save()
    {
        if (IsOther && string.IsNullOrWhiteSpace(Title)) { Error = "Enter a name for the document, for example \"Birth certificate\"."; return; }
        if (string.IsNullOrWhiteSpace(Country)) { Error = "Enter the issuing country."; return; }
        if (string.IsNullOrWhiteSpace(HolderName)) { Error = "Enter the holder's name."; return; }
        if (string.IsNullOrWhiteSpace(DocumentNumber)) { Error = "Enter the document number."; return; }
        if (IssueDate is { } i && ExpiryDate is { } x && x < i) { Error = "The expiry date is before the issue date."; return; }
        if (WarnDays is < 0 or > 3650) { Error = "Warning days must be between 0 and 3650."; return; }

        var record = DetailViewModel.Clone(_original);
        record.Type = Type;
        record.Title = IsOther ? Title.Trim() : null;
        record.Country = Country.Trim();
        record.HolderName = HolderName.Trim();
        record.DocumentNumber = NumberFormats.Tidy(Type, Country, DocumentNumber);
        record.IssuingAuthority = string.IsNullOrWhiteSpace(IssuingAuthority) ? null : IssuingAuthority.Trim();
        record.IssueDate = IssueDate is { } id ? DateOnly.FromDateTime(id) : null;
        record.ExpiryDate = Expiry;
        record.ReminderDays = WarnDays;
        record.Notes = string.IsNullOrWhiteSpace(Notes) ? null : Notes.Trim();
        if (Mode == EditMode.Renew || record.ExpiryDate != _original.ExpiryDate) record.SnoozedUntil = null;

        var oldScan = _original.ScanFileName;
        if (_pendingScan is not null)
        {
            record.ScanFileName = _shell.Repository.ImportScan(_pendingScan);
            record.ScanOriginalName = Path.GetFileName(_pendingScan);
        }
        else if (_scanRemoved)
        {
            record.ScanFileName = null;
            record.ScanOriginalName = null;
        }

        var (text, kind) = Mode switch
        {
            EditMode.Renew => ($"Renewed · new expiry {record.ExpiryDate?.ToString("dd MMM yyyy") ?? "none"}", ActivityKind.Renewed),
            EditMode.Add => ("Record created", ActivityKind.Created),
            _ => ("Details edited", ActivityKind.Updated)
        };
        await _shell.Repository.SaveAsync(record, text, kind);
        if (_pendingScan is not null)
            await _shell.Repository.AddActivityAsync(record.Id, ActivityKind.ScanAttached, "Scan attached");
        else if (_scanRemoved && oldScan is not null)
            await _shell.Repository.AddActivityAsync(record.Id, ActivityKind.ScanRemoved, "Scan removed");
        if (oldScan is not null && oldScan != record.ScanFileName) _shell.Repository.DeleteScan(oldScan);

        _shell.ShowToast(Mode == EditMode.Add ? "Document added" : "Changes saved");
        await _shell.EditorClosedAsync(record.Id);
    }
}
