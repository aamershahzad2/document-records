using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Markup;
using System.Windows.Threading;
using DocumentRecords.App.Services;
using DocumentRecords.App.ViewModels;
using DocumentRecords.App.Views;
using DocumentRecords.Core.Data;
using DocumentRecords.Core.Models;

namespace DocumentRecords.App;

public partial class App : Application
{
    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += OnUnhandledException;
        // Single-line text boxes swallow the mouse wheel; pass it on so the page or drawer scrolls.
        EventManager.RegisterClassHandler(typeof(TextBox), UIElement.PreviewMouseWheelEvent,
            new MouseWheelEventHandler(ForwardMouseWheel));
        // WPF defaults to en-US; use the Windows regional settings for dates instead.
        FrameworkElement.LanguageProperty.OverrideMetadata(typeof(FrameworkElement),
            new FrameworkPropertyMetadata(XmlLanguage.GetLanguage(CultureInfo.CurrentCulture.IetfLanguageTag)));

        var paths = AppPaths.Default();
        var settings = AppSettings.Load(paths.SettingsFile);
        if (string.IsNullOrWhiteSpace(settings.DisplayName))
            settings.DisplayName = CultureInfo.CurrentCulture.TextInfo.ToTitleCase(Environment.UserName.ToLowerInvariant());
        ThemeManager.Apply(settings.Theme, settings.Accent);

        var repository = new DocumentRepository(paths);
        var shell = new ShellViewModel(repository, settings);
        var window = new MainWindow { DataContext = shell };
        MainWindow = window;
        window.Show();

        await shell.LoadAsync();
        shell.RunAutomaticBackupIfDue();
        shell.ShowStartupReminderIfNeeded();
    }

    private static void ForwardMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (e.Handled || sender is not TextBox box || box.AcceptsReturn) return;
        e.Handled = true;
        var parent = VisualTreeHelper.GetParent(box) as UIElement;
        while (parent is not null and not ScrollViewer) parent = VisualTreeHelper.GetParent(parent) as UIElement;
        parent?.RaiseEvent(new MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta) { RoutedEvent = UIElement.MouseWheelEvent, Source = box });
    }

    private static void OnUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        MessageBox.Show(e.Exception.Message, "Something went wrong", MessageBoxButton.OK, MessageBoxImage.Error);
        e.Handled = true;
    }
}
