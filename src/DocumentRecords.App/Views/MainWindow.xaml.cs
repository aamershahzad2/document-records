using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using DocumentRecords.App.Services;
using DocumentRecords.App.ViewModels;

namespace DocumentRecords.App.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        PreviewKeyDown += OnPreviewKeyDown;
        SourceInitialized += (_, _) => ApplyTitleBarTheme();
        ThemeManager.ThemeChanged += ApplyTitleBarTheme;
    }

    private ShellViewModel Shell => (ShellViewModel)DataContext;

    private void OnOverlayClick(object sender, MouseButtonEventArgs e) => Shell.Editor?.CancelCommand.Execute(null);

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            // Let an open dropdown or calendar close first.
            if (IsInsideOpenPopup(e.OriginalSource as DependencyObject) || IsInsideOpenPopup(Keyboard.FocusedElement as DependencyObject))
                return;
            if (Shell.Editor is not null) { Shell.Editor.CancelCommand.Execute(null); e.Handled = true; }
            else if (Shell.Reminder is not null) { Shell.CloseReminder(false); e.Handled = true; }
        }
        else if (e.Key == Key.K && Keyboard.Modifiers == ModifierKeys.Control)
        {
            if (Shell.CurrentPage is not DocumentsViewModel and not DashboardViewModel) Shell.Navigate("Documents");
            Dispatcher.BeginInvoke(() => SearchFocus.Request(), System.Windows.Threading.DispatcherPriority.Loaded);
            e.Handled = true;
        }
    }

    private static bool IsInsideOpenPopup(DependencyObject? d)
    {
        while (d is not null)
        {
            switch (d)
            {
                case ComboBox { IsDropDownOpen: true }:
                case DatePicker { IsDropDownOpen: true }:
                case Calendar:
                case Popup { IsOpen: true }:
                    return true;
            }
            d = (d is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(d) : null)
                ?? LogicalTreeHelper.GetParent(d)
                ?? (d as FrameworkElement)?.TemplatedParent;
        }
        return false;
    }

    // ----- Dark title bar on Windows 10 (1809+) and 11 -----
    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    private void ApplyTitleBarTheme()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero) return;
        int dark = ThemeManager.IsDark ? 1 : 0;
        if (DwmSetWindowAttribute(hwnd, 20, ref dark, sizeof(int)) != 0)
            DwmSetWindowAttribute(hwnd, 19, ref dark, sizeof(int));
    }
}

/// <summary>Lets the window ask whichever page is shown to focus its search box.</summary>
public static class SearchFocus
{
    public static event Action? Requested;
    public static void Request() => Requested?.Invoke();
}
