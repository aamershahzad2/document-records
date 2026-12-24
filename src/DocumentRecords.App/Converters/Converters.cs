using System.Globalization;
using System.Windows;
using System.Windows.Data;
using DocumentRecords.App.Services;
using DocumentRecords.Core.Models;

namespace DocumentRecords.App.Converters;

/// <summary>Status -> theme brush. Mode: Fore, Soft, Line.</summary>
public class StatusBrushConverter : IValueConverter
{
    public string Mode { get; set; } = "Fore";

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var mode = parameter as string ?? Mode;
        var baseKey = value switch
        {
            ExpiryStatus.Expired => "Danger",
            ExpiryStatus.ExpiringSoon => "Warn",
            ExpiryStatus.Valid => "Success",
            _ => "Neutral"
        };
        return ThemeManager.Brush(baseKey + (mode == "Fore" ? "" : mode) + "Brush");
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>DocumentType -> type colour. Parameter "Soft" for the tile background.</summary>
public class TypeBrushConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        ThemeManager.Brush($"Type.{value}{parameter as string}Brush");

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

public class TypeGlyphConverter : IValueConverter
{
    public static string Glyph(DocumentType t) => t switch
    {
        DocumentType.Passport => "",
        DocumentType.NationalIdCard => "",
        DocumentType.ResidencePermit => "",
        DocumentType.Visa => "",
        DocumentType.DrivingLicence => "",
        _ => ""
    };

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is DocumentType t ? Glyph(t) : "";

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>true -> Visible. Parameter "Invert" flips it. Also treats non-empty strings / non-null / non-zero as true.</summary>
public class VisibleConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        bool v = value switch
        {
            bool b => b,
            string s => !string.IsNullOrWhiteSpace(s),
            int i => i != 0,
            null => false,
            _ => true
        };
        if (parameter as string == "Invert") v = !v;
        return v ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>Compares a value with the parameter (as string). Used for radio-button style choices.</summary>
public class EqualsConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        string.Equals(value?.ToString(), parameter?.ToString(), StringComparison.OrdinalIgnoreCase);

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is true ? parameter : Binding.DoNothing;
}
