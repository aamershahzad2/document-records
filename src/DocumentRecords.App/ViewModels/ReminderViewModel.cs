using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DocumentRecords.Core.Models;

namespace DocumentRecords.App.ViewModels;

/// <summary>The startup reminder popup.</summary>
public partial class ReminderViewModel : ObservableObject
{
    private readonly ShellViewModel _shell;

    public ReminderViewModel(ShellViewModel shell, IReadOnlyList<DocumentItemViewModel> due)
    {
        _shell = shell;
        var sorted = due.OrderBy(d => d.SortExpiry).ToList();
        Items = sorted.Take(5).ToList();
        More = sorted.Count > 5 ? $"+ {sorted.Count - 5} more" : "";
        Expired = sorted.Count(d => d.Status == ExpiryStatus.Expired);
        Soon = sorted.Count - Expired;
        Title = $"{sorted.Count} {(sorted.Count == 1 ? "document needs" : "documents need")} attention";
        Subtitle = (Expired, Soon) switch
        {
            (> 0, > 0) => $"{Expired} {(Expired == 1 ? "has" : "have")} expired and {Soon} {(Soon == 1 ? "reaches its" : "reach their")} warning window soon.",
            (> 0, _) => $"{Expired} {(Expired == 1 ? "has" : "have")} expired.",
            _ => $"{Soon} {(Soon == 1 ? "reaches its" : "reach their")} warning window soon."
        };
    }

    public IReadOnlyList<DocumentItemViewModel> Items { get; }
    public string More { get; }
    public int Expired { get; }
    public int Soon { get; }
    public string ExpiredText => $"{Expired} expired";
    public string SoonText => $"{Soon} expiring soon";
    public string Title { get; }
    public string Subtitle { get; }

    [ObservableProperty] private bool _hideToday;

    [RelayCommand]
    private void Later() => _shell.CloseReminder(HideToday);

    [RelayCommand]
    private void Review()
    {
        _shell.CloseReminder(HideToday);
        _shell.ShowDocuments("Attention");
    }

    [RelayCommand]
    private async Task Open(DocumentItemViewModel item)
    {
        _shell.CloseReminder(HideToday);
        await _shell.OpenDocumentCommand.ExecuteAsync(item);
    }
}
