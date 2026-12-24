using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using DocumentRecords.App.ViewModels;

namespace DocumentRecords.App.Views;

public partial class DocumentsView : UserControl
{
    public DocumentsView() => InitializeComponent();

    private DocumentsViewModel Vm => (DocumentsViewModel)DataContext;

    private void OnFilter(object sender, RoutedEventArgs e)
    {
        if (sender is RadioButton { Tag: string tag } && DataContext is DocumentsViewModel vm) vm.Filter = tag;
    }

    private static DocumentItemViewModel? ItemOf(object sender) =>
        (sender as FrameworkElement)?.DataContext as DocumentItemViewModel;

    private void OnRowDoubleClick(object sender, MouseButtonEventArgs e)
    {
        var source = e.OriginalSource as DependencyObject;
        while (source is not null and not ListBoxItem) source = VisualTreeHelper.GetParent(source);
        if (source is ListBoxItem { DataContext: DocumentItemViewModel item })
            Vm.Shell.OpenDocumentCommand.Execute(item);
    }

    private void OnListKey(object sender, KeyEventArgs e)
    {
        if (Vm.Selected is not { } item) return;
        if (e.Key == Key.Delete) { Vm.Shell.DeleteDocumentCommand.Execute(item); e.Handled = true; }
        else if (e.Key == Key.Enter) { Vm.Shell.OpenDocumentCommand.Execute(item); e.Handled = true; }
    }

    private void OnOpenClick(object sender, RoutedEventArgs e)
    {
        if (ItemOf(sender) is { } item) Vm.Shell.OpenDocumentCommand.Execute(item);
    }

    private void OnEditClick(object sender, RoutedEventArgs e)
    {
        if (ItemOf(sender) is { } item) Vm.Shell.EditDocumentCommand.Execute(item);
    }

    private void OnMore(object sender, RoutedEventArgs e)
    {
        if (ItemOf(sender) is not { } item || sender is not Button button) return;
        var menu = new ContextMenu { PlacementTarget = button, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
        void Add(string glyph, string text, Action action, bool enabled = true)
        {
            var mi = new MenuItem { Header = text, Tag = glyph, IsEnabled = enabled };
            mi.Click += (_, _) => action();
            menu.Items.Add(mi);
        }
        Add("", "Open", () => Vm.Shell.OpenDocumentCommand.Execute(item));
        Add("", "Edit", () => Vm.Shell.EditDocumentCommand.Execute(item));
        Add("", "Open scan", () => Vm.Shell.OpenScanCommand.Execute(item), item.HasScan);
        Add("", "Delete", () => Vm.Shell.DeleteDocumentCommand.Execute(item));
        menu.IsOpen = true;
    }
}
