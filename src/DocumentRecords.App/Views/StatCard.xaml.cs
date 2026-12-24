using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using DocumentRecords.App.ViewModels;
using DocumentRecords.Core.Models;

namespace DocumentRecords.App.Views;

public partial class StatCard : UserControl
{
    public static readonly DependencyProperty GlyphProperty = DependencyProperty.Register(nameof(Glyph), typeof(string), typeof(StatCard));
    public static readonly DependencyProperty StatusProperty = DependencyProperty.Register(nameof(Status), typeof(ExpiryStatus), typeof(StatCard));
    public static readonly DependencyProperty CountProperty = DependencyProperty.Register(nameof(Count), typeof(int), typeof(StatCard));
    public static readonly DependencyProperty LabelProperty = DependencyProperty.Register(nameof(Label), typeof(string), typeof(StatCard));
    public static readonly DependencyProperty NoteProperty = DependencyProperty.Register(nameof(Note), typeof(string), typeof(StatCard));
    public static readonly DependencyProperty FractionProperty = DependencyProperty.Register(nameof(Fraction), typeof(double), typeof(StatCard));

    public string Glyph { get => (string)GetValue(GlyphProperty); set => SetValue(GlyphProperty, value); }
    public ExpiryStatus Status { get => (ExpiryStatus)GetValue(StatusProperty); set => SetValue(StatusProperty, value); }
    public int Count { get => (int)GetValue(CountProperty); set => SetValue(CountProperty, value); }
    public string Label { get => (string)GetValue(LabelProperty); set => SetValue(LabelProperty, value); }
    public string Note { get => (string)GetValue(NoteProperty); set => SetValue(NoteProperty, value); }
    public double Fraction { get => (double)GetValue(FractionProperty); set => SetValue(FractionProperty, value); }
    /// <summary>Documents-page filter opened on click.</summary>
    public string? Filter { get; set; }

    public StatCard()
    {
        InitializeComponent();
        MouseLeftButtonUp += OnClick;
    }

    private void OnClick(object sender, MouseButtonEventArgs e)
    {
        if (Filter is not null && DataContext is DashboardViewModel vm) vm.Shell.ShowDocuments(Filter);
    }
}
