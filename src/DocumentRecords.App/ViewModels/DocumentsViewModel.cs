using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DocumentRecords.Core.Models;

namespace DocumentRecords.App.ViewModels;

public record TypeOption(DocumentType? Type, string Name)
{
    public override string ToString() => Name;
}

public partial class DocumentsViewModel : ObservableObject
{
    private readonly ShellViewModel _shell;

    public DocumentsViewModel(ShellViewModel shell)
    {
        _shell = shell;
        TypeOptions = [new(null, "Type: All"), .. Enum.GetValues<DocumentType>().Select(t => new TypeOption(t, "Type: " + t.ToDisplay()))];
        _typeFilter = TypeOptions[0];
        shell.DataChanged += Apply;
    }

    public ShellViewModel Shell => _shell;
    public ObservableCollection<DocumentItemViewModel> Items { get; } = [];
    public IReadOnlyList<TypeOption> TypeOptions { get; }
    public IReadOnlyList<string> SortOptions { get; } =
        ["Sort: Soonest expiry", "Sort: Latest expiry", "Sort: Holder", "Sort: Document type", "Sort: Recently added"];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsAttentionFilter))]
    private string _filter = "All";

    public bool IsAttentionFilter => Filter == "Attention";
    [ObservableProperty] private string _searchText = "";
    [ObservableProperty] private TypeOption _typeFilter;
    [ObservableProperty] private string _sort = "Sort: Soonest expiry";
    [ObservableProperty] private bool _isGridView;
    [ObservableProperty] private DocumentItemViewModel? _selected;
    [ObservableProperty] private string _subtitle = "";
    [ObservableProperty] private string _footer = "";
    [ObservableProperty] private int _countAll;
    [ObservableProperty] private int _countExpired;
    [ObservableProperty] private int _countSoon;
    [ObservableProperty] private int _countValid;
    [ObservableProperty] private int _countNoExpiry;
    [ObservableProperty] private bool _isEmpty;

    public double RowHeight => _shell.Settings.CompactRows ? 46 : 62;
    public void NotifyCompact() => OnPropertyChanged(nameof(RowHeight));

    partial void OnFilterChanged(string value) => Apply();
    partial void OnSearchTextChanged(string value) => Apply();
    partial void OnTypeFilterChanged(TypeOption value) => Apply();
    partial void OnSortChanged(string value) => Apply();

    public void Apply()
    {
        var all = _shell.Items;
        CountAll = all.Count;
        CountExpired = all.Count(i => i.Status == ExpiryStatus.Expired);
        CountSoon = all.Count(i => i.Status == ExpiryStatus.ExpiringSoon);
        CountValid = all.Count(i => i.Status == ExpiryStatus.Valid);
        CountNoExpiry = all.Count(i => i.Status == ExpiryStatus.NoExpiry);
        var holders = all.Select(i => i.HolderName.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count();
        var countries = all.Select(i => i.Country.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count();
        Subtitle = $"All records · {holders} {(holders == 1 ? "holder" : "holders")} · {countries} {(countries == 1 ? "country" : "countries")}";

        IEnumerable<DocumentItemViewModel> q = all.Where(i => i.Matches(SearchText));
        q = Filter switch
        {
            "Expired" => q.Where(i => i.Status == ExpiryStatus.Expired),
            "Soon" => q.Where(i => i.Status == ExpiryStatus.ExpiringSoon),
            "Valid" => q.Where(i => i.Status == ExpiryStatus.Valid),
            "NoExpiry" => q.Where(i => i.Status == ExpiryStatus.NoExpiry),
            "Attention" => q.Where(i => i.IsAttention),
            _ => q
        };
        if (TypeFilter.Type is { } t) q = q.Where(i => i.Type == t);
        q = Sort switch
        {
            "Sort: Latest expiry" => q.OrderByDescending(i => i.Record.ExpiryDate ?? DateOnly.MinValue),
            "Sort: Holder" => q.OrderBy(i => i.HolderName).ThenBy(i => i.SortExpiry),
            "Sort: Document type" => q.OrderBy(i => i.Type).ThenBy(i => i.SortExpiry),
            "Sort: Recently added" => q.OrderByDescending(i => i.Record.CreatedAt),
            _ => q.OrderBy(i => i.SortExpiry)
        };

        var keep = Selected?.Id;
        Items.Clear();
        foreach (var i in q) Items.Add(i);
        Selected = Items.FirstOrDefault(i => i.Id == keep);
        IsEmpty = Items.Count == 0;
        var sortText = Sort.Replace("Sort: ", "").ToLowerInvariant();
        Footer = $"Showing {Items.Count} of {all.Count} documents · sorted by {sortText}";
    }

    [RelayCommand]
    private void ToggleExpirySort() =>
        Sort = Sort == "Sort: Soonest expiry" ? "Sort: Latest expiry" : "Sort: Soonest expiry";

    [RelayCommand]
    private void SetView(string view) => IsGridView = view == "Grid";
}
