using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace DocumentRecords.App.ViewModels;

public partial class RemindersViewModel : ObservableObject
{
    private readonly ShellViewModel _shell;

    public RemindersViewModel(ShellViewModel shell)
    {
        _shell = shell;
        shell.DataChanged += Refresh;
    }

    public ShellViewModel Shell => _shell;

    [ObservableProperty] private IReadOnlyList<DocumentItemViewModel> _due = [];
    [ObservableProperty] private IReadOnlyList<DocumentItemViewModel> _snoozed = [];
    [ObservableProperty] private string _subtitle = "";

    public void Refresh()
    {
        Due = _shell.Items.Where(i => i.NeedsReminder).OrderBy(i => i.SortExpiry).ToList();
        Snoozed = _shell.Items.Where(i => i.IsAttention && i.IsSnoozed).OrderBy(i => i.SortExpiry).ToList();
        Subtitle = Due.Count == 0
            ? "Nothing needs your attention right now."
            : $"{Due.Count} {(Due.Count == 1 ? "document needs" : "documents need")} attention";
    }

    [RelayCommand]
    private void Renew(DocumentItemViewModel item) => _shell.RenewDocument(item);

    [RelayCommand]
    private async Task Snooze(DocumentItemViewModel item)
    {
        await _shell.Repository.SetSnoozeAsync(item.Id, DateOnly.FromDateTime(DateTime.Today).AddDays(7));
        await _shell.LoadAsync();
        _shell.ShowToast("Reminder snoozed for 7 days");
    }

    [RelayCommand]
    private async Task Unsnooze(DocumentItemViewModel item)
    {
        await _shell.Repository.SetSnoozeAsync(item.Id, null);
        await _shell.LoadAsync();
    }
}
