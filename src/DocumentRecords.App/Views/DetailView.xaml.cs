using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Shapes;
using DocumentRecords.App.Services;
using DocumentRecords.App.ViewModels;

namespace DocumentRecords.App.Views;

public partial class DetailView : UserControl
{
    public DetailView() => InitializeComponent();

    private void OnPreviewClick(object sender, MouseButtonEventArgs e) =>
        (DataContext as DetailViewModel)?.OpenScanCommand.Execute(null);

    private void OnDotLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is Ellipse { DataContext: ActivityRow row } dot) dot.Fill = ThemeManager.Brush(row.BrushKey);
    }
}
