using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;
using DocumentRecords.Core.Models;
using Microsoft.Win32;

namespace DocumentRecords.App.Services;

/// <summary>Builds all colour resources in code, so light, dark and the accent colour can be swapped at runtime.</summary>
public static class ThemeManager
{
    public static event Action? ThemeChanged;
    public static bool IsDark { get; private set; }

    public static readonly string[] Accents = ["#4F46E5", "#0891B2", "#059669", "#DB2777", "#EA580C"];

    private static readonly Dictionary<string, (string Light, string Dark)> Palette = new()
    {
        ["Bg"] = ("#E8ECF3", "#0B1020"),
        ["Surface"] = ("#FFFFFF", "#141A2E"),
        ["Sidebar"] = ("#FFFFFF", "#10162A"),
        ["Line"] = ("#D3DAE6", "#262E4D"),
        ["Alt"] = ("#E9EDF5", "#1C2340"),
        ["Hover"] = ("#F0F3F9", "#182038"),
        ["Input"] = ("#F9FAFC", "#141A2E"),
        ["InputLine"] = ("#C3CCDA", "#262E4D"),
        ["Text"] = ("#0F172A", "#E5E7EB"),
        ["Muted"] = ("#4F5D73", "#94A3B8"),
        ["Faint"] = ("#7C899D", "#64748B"),
        ["OnPrimary"] = ("#FFFFFF", "#FFFFFF"),
        ["OnStatus"] = ("#FFFFFF", "#0B1020"),
        ["ChipSel"] = ("#0F172A", "#E5E7EB"),
        ["ChipSelText"] = ("#FFFFFF", "#0B1020"),
        ["Danger"] = ("#E11D48", "#FB7185"),
        ["DangerSoft"] = ("#FFE4EA", "#3A1424"),
        ["DangerLine"] = ("#FBC4D0", "#6B2238"),
        ["Warn"] = ("#D97706", "#FBBF24"),
        ["WarnSoft"] = ("#FEF3C7", "#3A2A0C"),
        ["Success"] = ("#059669", "#34D399"),
        ["SuccessSoft"] = ("#D1FAE5", "#0F3B2E"),
        ["Neutral"] = ("#64748B", "#94A3B8"),
        ["NeutralSoft"] = ("#E4E9F0", "#1F2740"),
        ["Overlay"] = ("#660F172A", "#99000000"),
        ["Type.Passport"] = ("#4F46E5", "#A5B4FC"),
        ["Type.PassportSoft"] = ("#EEF0FF", "#252B5C"),
        ["Type.NationalIdCard"] = ("#0891B2", "#22D3EE"),
        ["Type.NationalIdCardSoft"] = ("#E0F2FE", "#0E3446"),
        ["Type.ResidencePermit"] = ("#7C3AED", "#C4B5FD"),
        ["Type.ResidencePermitSoft"] = ("#F3E8FF", "#2E1F52"),
        ["Type.Visa"] = ("#DB2777", "#F472B6"),
        ["Type.VisaSoft"] = ("#FCE7F3", "#3B1530"),
        ["Type.DrivingLicence"] = ("#EA580C", "#FB923C"),
        ["Type.DrivingLicenceSoft"] = ("#FFEDD5", "#3B2010"),
        ["Type.Other"] = ("#64748B", "#94A3B8"),
        ["Type.OtherSoft"] = ("#E6EBF2", "#1F2740"),
    };

    public static bool SystemPrefersDark()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("AppsUseLightTheme") is int v && v == 0;
        }
        catch { return false; }
    }

    public static void Apply(AppTheme mode, string accentHex)
    {
        IsDark = mode == AppTheme.Dark || (mode == AppTheme.System && SystemPrefersDark());
        var res = Application.Current.Resources;
        foreach (var (key, pair) in Palette)
            res[key + "Brush"] = Freeze(new SolidColorBrush(Parse(IsDark ? pair.Dark : pair.Light)));

        var accent = Parse(Accents.Contains(accentHex) ? accentHex : Accents[0]);
        var surface = Parse(IsDark ? Palette["Surface"].Dark : Palette["Surface"].Light);
        var primary = IsDark ? Mix(accent, Colors.White, 0.12) : accent;
        res["PrimaryBrush"] = Freeze(new SolidColorBrush(primary));
        res["PrimaryHoverBrush"] = Freeze(new SolidColorBrush(Mix(primary, IsDark ? Colors.White : Colors.Black, 0.12)));
        res["PrimarySoftBrush"] = Freeze(new SolidColorBrush(Mix(surface, accent, IsDark ? 0.28 : 0.13)));
        res["PrimaryTextBrush"] = Freeze(new SolidColorBrush(IsDark ? Mix(accent, Colors.White, 0.45) : accent));
        res["PrimaryColor"] = primary;
        var hero = new LinearGradientBrush(accent, Mix(accent, Parse("#9333EA"), 0.75), new Point(0, 1), new Point(1, 0));
        res["HeroBrush"] = Freeze(hero);
        res["ShadowColor"] = IsDark ? Colors.Black : Parse("#1E293B");
        // Light theme: cards lift off the grey page with a soft shadow. Dark theme keeps its flat look.
        if (IsDark)
            res.Remove("CardEffect");
        else
            res["CardEffect"] = Freeze(new DropShadowEffect
            {
                BlurRadius = 14, ShadowDepth = 2, Direction = 270, Opacity = 0.10, Color = Parse("#0F172A")
            });
        ThemeChanged?.Invoke();
    }

    public static Brush Brush(string key) =>
        Application.Current.Resources[key] as Brush ?? Brushes.Transparent;

    private static T Freeze<T>(T f) where T : Freezable { f.Freeze(); return f; }

    public static Color Parse(string hex) => (Color)ColorConverter.ConvertFromString(hex);

    private static Color Mix(Color a, Color b, double t) => Color.FromRgb(
        (byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));
}
