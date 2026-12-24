using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using DocumentRecords.App.ViewModels;

namespace DocumentRecords.App.Views;

public partial class RemindersView : UserControl
{
    public RemindersView() => InitializeComponent();

    private void OnOpen(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: DocumentItemViewModel item } && DataContext is RemindersViewModel vm)
            vm.Shell.OpenDocumentCommand.Execute(item);
    }
}
