using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using DocumentRecords.App.ViewModels;

namespace DocumentRecords.App.Views;

public partial class DashboardView : UserControl
{
    public DashboardView() => InitializeComponent();

    private DashboardViewModel Vm => (DashboardViewModel)DataContext;

    private void OnRange(object sender, RoutedEventArgs e)
    {
        if (sender is RadioButton { Tag: string tag } && DataContext is DashboardViewModel vm) vm.RangeMonths = int.Parse(tag);
    }

    private void OnHeroClick(object sender, MouseButtonEventArgs e) => Vm.Shell.ShowDocuments("All");

    private void OnOpen(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is FrameworkElement { DataContext: DocumentItemViewModel item })
        {
            e.Handled = true;
            Vm.Shell.OpenDocumentCommand.Execute(item);
        }
    }
}
