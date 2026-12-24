using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace DocumentRecords.App.Controls;

public record TimelinePoint(DateOnly Date, string Label, Brush Brush);

/// <summary>Horizontal month axis with a dot (and label) per document expiry.</summary>
public class ExpiryTimeline : FrameworkElement
{
    public static readonly DependencyProperty PointsProperty = DependencyProperty.Register(nameof(Points),
        typeof(IReadOnlyList<TimelinePoint>), typeof(ExpiryTimeline),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty MonthsProperty = DependencyProperty.Register(nameof(Months), typeof(int),
        typeof(ExpiryTimeline), new FrameworkPropertyMetadata(12, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty AxisBrushProperty = DependencyProperty.Register(nameof(AxisBrush), typeof(Brush),
        typeof(ExpiryTimeline), new FrameworkPropertyMetadata(Brushes.LightGray, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty TextBrushProperty = DependencyProperty.Register(nameof(TextBrush), typeof(Brush),
        typeof(ExpiryTimeline), new FrameworkPropertyMetadata(Brushes.Gray, FrameworkPropertyMetadataOptions.AffectsRender));

    public IReadOnlyList<TimelinePoint>? Points { get => (IReadOnlyList<TimelinePoint>?)GetValue(PointsProperty); set => SetValue(PointsProperty, value); }
    public int Months { get => (int)GetValue(MonthsProperty); set => SetValue(MonthsProperty, value); }
    public Brush AxisBrush { get => (Brush)GetValue(AxisBrushProperty); set => SetValue(AxisBrushProperty, value); }
    public Brush TextBrush { get => (Brush)GetValue(TextBrushProperty); set => SetValue(TextBrushProperty, value); }

    public ExpiryTimeline() { Height = 80; }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth;
        if (w <= 0) return;
        var dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var face = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
        var bold = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
        var today = DateOnly.FromDateTime(DateTime.Today);
        var start = new DateOnly(today.Year, today.Month, 1);
        int months = Math.Max(1, Months);
        var end = start.AddMonths(months);
        double axisY = 44, left = 8, right = w - 8;
        double X(DateOnly d) => left + (right - left) * (d.DayNumber - start.DayNumber) / (double)(end.DayNumber - start.DayNumber);

        dc.DrawRoundedRectangle(AxisBrush, null, new Rect(left, axisY - 1.5, right - left, 3), 1.5, 1.5);

        // Month labels (skip some when the range is long and space is tight).
        int step = months > 12 ? 2 : 1;
        for (int i = 0; i < months; i += step)
        {
            var m = start.AddMonths(i);
            var t = new FormattedText(m.ToString("MMM", CultureInfo.CurrentCulture).ToUpperInvariant(), CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight, face, 10.5, TextBrush, dpi);
            dc.DrawText(t, new Point(X(m) + 2, axisY + 16));
        }

        if (Points is null) return;
        var rows = new List<double>[] { new(), new() }; // label rows to reduce overlap
        foreach (var p in Points.OrderBy(p => p.Date))
        {
            var d = p.Date < start ? start : p.Date;
            if (d >= end) continue;
            var x = X(d);
            dc.DrawEllipse(p.Brush, new Pen(Brushes.Transparent, 0), new Point(x, axisY), 4.5, 4.5);
            var label = new FormattedText(p.Label, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, bold, 11, p.Brush, dpi);
            int row = rows[0].Count == 0 || x - rows[0][^1] > label.Width + 6 ? 0 : 1;
            if (row == 1 && rows[1].Count > 0 && x - rows[1][^1] < label.Width + 6) row = 0;
            rows[row].Add(x);
            var lx = Math.Clamp(x - 6, 0, Math.Max(0, w - label.Width));
            dc.DrawText(label, new Point(lx, row == 0 ? 4 : 18));
        }
    }
}
