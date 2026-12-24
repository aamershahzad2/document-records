using System.Windows;
using System.Windows.Controls;
using DocumentRecords.App.ViewModels;

namespace DocumentRecords.App.Views;

public partial class SettingsView : UserControl
{
    public SettingsView() => InitializeComponent();

    private void OnTokenLoaded(object sender, RoutedEventArgs e)
    {
        if (DataContext is SettingsViewModel vm && TokenBox.Password != vm.WhatsAppAccessToken)
            TokenBox.Password = vm.WhatsAppAccessToken;
    }

    private void OnTokenLostFocus(object sender, RoutedEventArgs e)
    {
        if (DataContext is SettingsViewModel vm) vm.WhatsAppAccessToken = TokenBox.Password;
    }

    private void OnSwatchLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is RadioButton { DataContext: string hex } rb && DataContext is SettingsViewModel vm)
            rb.IsChecked = string.Equals(vm.Accent, hex, StringComparison.OrdinalIgnoreCase);
    }
}
