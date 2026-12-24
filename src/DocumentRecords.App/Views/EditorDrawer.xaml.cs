using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using DocumentRecords.App.ViewModels;

namespace DocumentRecords.App.Views;

public partial class EditorDrawer : UserControl
{
    public EditorDrawer()
    {
        InitializeComponent();
        DataContextChanged += (_, e) =>
        {
            if (e.OldValue is DocumentEditViewModel old) old.PropertyChanged -= OnVmChanged;
            if (e.NewValue is DocumentEditViewModel vm) vm.PropertyChanged += OnVmChanged;
            BuildTypeTiles();
        };
    }

    private DocumentEditViewModel? Vm => DataContext as DocumentEditViewModel;

    private void BuildTypeTiles()
    {
        TypeGrid.Children.Clear();
        if (Vm is not { } vm) return;
        foreach (var choice in vm.TypeChoices)
        {
            var rb = new RadioButton { Content = choice, IsChecked = choice.Type == vm.Type };
            rb.Checked += (_, _) => vm.Type = choice.Type;
            TypeGrid.Children.Add(rb);
        }
    }

    // The type can change from a photo reading, so keep the tiles in step.
    private void OnVmChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(DocumentEditViewModel.Type) || Vm is not { } vm) return;
        foreach (var rb in TypeGrid.Children.OfType<RadioButton>())
            if (rb.Content is TypeChoice c && c.Type == vm.Type && rb.IsChecked != true) rb.IsChecked = true;
    }

    private void OnDragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void OnDrop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is string[] { Length: > 0 } files) Vm?.UseScanFile(files[0]);
    }

    private void OnPhotoDrop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is string[] { Length: > 0 } files && Vm is { } vm) _ = vm.FillFromFileAsync(files[0]);
    }

    private void OnDropZoneClick(object sender, MouseButtonEventArgs e) => Vm?.ChooseScanCommand.Execute(null);
}
