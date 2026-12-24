using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace DocumentRecords.App.Controls;

/// <summary>Small country flag. Pakistan and Germany are drawn; other countries show a short code.</summary>
public class FlagIcon : FrameworkElement
{
    public static readonly DependencyProperty CountryProperty = DependencyProperty.Register(nameof(Country), typeof(string),
        typeof(FlagIcon), new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.AffectsRender));

    public string Country { get => (string)GetValue(CountryProperty); set => SetValue(CountryProperty, value); }

    public FlagIcon() { Width = 18; Height = 13; }

    private static readonly Dictionary<string, string> Codes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["United Kingdom"] = "GB", ["United Arab Emirates"] = "AE", ["Saudi Arabia"] = "SA",
        ["European Union"] = "EU", ["United States"] = "US", ["France"] = "FR", ["Austria"] = "AT",
        ["Switzerland"] = "CH", ["Turkey"] = "TR", ["India"] = "IN", ["Netherlands"] = "NL", ["Italy"] = "IT",
        ["Spain"] = "ES", ["Canada"] = "CA", ["Qatar"] = "QA",
    };

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        if (w <= 0 || h <= 0) return;
        var rect = new Rect(0, 0, w, h);
        dc.PushClip(new RectangleGeometry(rect, 2, 2));
        switch (Country?.Trim().ToLowerInvariant())
        {
            case "germany":
            case "deutschland":
                dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(0, 0, 0)), null, new Rect(0, 0, w, h / 3));
                dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(0xDD, 0, 0)), null, new Rect(0, h / 3, w, h / 3));
                dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(0xFF, 0xCE, 0)), null, new Rect(0, 2 * h / 3, w, h / 3 + 0.5));
                break;
            case "pakistan":
                var green = new SolidColorBrush(Color.FromRgb(0x01, 0x41, 0x1C));
                dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, w * 0.25, h));
                dc.DrawRectangle(green, null, new Rect(w * 0.25, 0, w * 0.75, h));
                var cx = w * 0.62; var cy = h * 0.5; var r = h * 0.3;
                dc.DrawEllipse(Brushes.White, null, new Point(cx, cy), r, r);
                dc.DrawEllipse(green, null, new Point(cx + r * 0.35, cy - r * 0.25), r * 0.85, r * 0.85);
                dc.DrawEllipse(Brushes.White, null, new Point(cx + r * 0.75, cy - r * 0.45), r * 0.22, r * 0.22);
                break;
            default:
                var code = Codes.TryGetValue(Country?.Trim() ?? "", out var c) ? c
                    : (Country?.Trim().Length >= 2 ? Country.Trim()[..2].ToUpperInvariant() : "··");
                dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8)), null, rect);
                var text = new FormattedText(code, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                    new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal),
                    h * 0.62, Brushes.White, VisualTreeHelper.GetDpi(this).PixelsPerDip);
                dc.DrawText(text, new Point((w - text.Width) / 2, (h - text.Height) / 2));
                break;
        }
        dc.Pop();
        dc.DrawRoundedRectangle(null, new Pen(new SolidColorBrush(Color.FromArgb(40, 0, 0, 0)), 0.5), rect, 2, 2);
    }
}
