using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using DocumentRecords.App.ViewModels;

namespace DocumentRecords.App.Views;

public partial class HeaderActions : UserControl
{
    public HeaderActions()
    {
        InitializeComponent();
        Loaded += (_, _) => SearchFocus.Requested += FocusSearch;
        Unloaded += (_, _) => SearchFocus.Requested -= FocusSearch;
    }

    private void FocusSearch()
    {
        Search.Focus();
        Keyboard.Focus(Search);
        Search.CaretIndex = Search.Text.Length;
    }

    private void OnSearchChanged(object sender, TextChangedEventArgs e)
    {
        // Typing on the dashboard jumps to the documents list, which shows the results.
        if (DataContext is ShellViewModel shell && Search.IsKeyboardFocused && shell.CurrentPage is not DocumentsViewModel
            && !string.IsNullOrEmpty(Search.Text))
        {
            shell.Documents.Filter = "All";
            shell.Navigate("Documents");
            Dispatcher.BeginInvoke(SearchFocus.Request, System.Windows.Threading.DispatcherPriority.Loaded);
        }
    }
}
