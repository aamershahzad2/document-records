// Fills an empty Document Records data folder with made-up records, opens the installed app and saves a
// picture of each page. Used by .github/workflows/build.yml on a fresh Windows machine.
// Usage: Screenshots <path to DocumentRecords.exe> <output folder>
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Automation;
using DocumentRecords.Core.Data;
using Screenshots;

if (args.Length != 2)
{
    Console.Error.WriteLine("Usage: Screenshots <path to DocumentRecords.exe> <output folder>");
    return 2;
}
Native.SetProcessDpiAwarenessContext(-4); // per-monitor v2, so coordinates are real pixels
var output = Directory.CreateDirectory(args[1]).FullName;
var paths = AppPaths.Default();
if (File.Exists(paths.DatabaseFile))
{
    Console.Error.WriteLine($"{paths.DatabaseFile} already exists. Not touching real data: run this on a clean Windows user.");
    return 3;
}
await DemoData.SeedAsync(paths);

using var app = Process.Start(new ProcessStartInfo(args[0]) { UseShellExecute = false })!;
try
{
    var window = WaitFor(() =>
    {
        app.Refresh();
        if (app.HasExited) throw new InvalidOperationException($"The app closed with exit code {app.ExitCode}.");
        return app.MainWindowHandle == IntPtr.Zero ? null : (object)app.MainWindowHandle;
    }, "main window") is IntPtr h ? h : IntPtr.Zero;
    Native.SetWindowPos(window, IntPtr.Zero, 0, 0, 1440, 900, 0x0040);
    Native.SetForegroundWindow(window);
    var root = AutomationElement.FromHandle(window);

    Find(root, "Remind me later");
    Capture("reminder");
    Click("Remind me later");
    Find(root, "Upcoming expiries");
    Capture("dashboard");

    Click("Documents");
    Find(root, "HOLDER");
    Capture("documents");

    Click("XX0000001", twice: true);
    Find(root, "Attached scan");
    Capture("details");

    Click("Edit");
    Find(root, "Fill in from a photo");
    Capture("edit");
    System.Windows.Forms.SendKeys.SendWait("{ESC}");
    Thread.Sleep(500);

    Click("Reminders");
    Capture("reminders");
    Click("Settings");
    Find(root, "Appearance");
    Capture("settings");

    Click("Dashboard");
    Click("Dark", last: true);
    Find(root, "Upcoming expiries");
    Capture("dashboard-dark");
    return 0;

    void Click(string text, bool twice = false, bool last = false)
    {
        var box = Find(root, text, last).Current.BoundingRectangle;
        Native.SetCursorPos((int)(box.X + box.Width / 2), (int)(box.Y + box.Height / 2));
        for (var i = 0; i < (twice ? 2 : 1); i++)
        {
            Native.mouse_event(0x0002, 0, 0, 0, 0);
            Native.mouse_event(0x0004, 0, 0, 0, 0);
            Thread.Sleep(60);
        }
        Thread.Sleep(700);
    }

    void Capture(string name)
    {
        Native.SetCursorPos(700, 5); // the title bar, so nothing is shown as hovered
        Thread.Sleep(1200);          // animations and scan preview
        Native.GetWindowRect(window, out var outer);
        Native.DwmGetWindowAttribute(window, 9, out var visible, Marshal.SizeOf<Native.Rect>()); // without the invisible resize border
        using var full = new Bitmap(outer.Right - outer.Left, outer.Bottom - outer.Top);
        using (var g = Graphics.FromImage(full))
        {
            var hdc = g.GetHdc();
            var ok = Native.PrintWindow(window, hdc, 2);
            g.ReleaseHdc(hdc);
            if (!ok) throw new InvalidOperationException($"Could not capture {name}.");
        }
        var crop = new Rectangle(visible.Left - outer.Left, visible.Top - outer.Top,
            visible.Right - visible.Left, visible.Bottom - visible.Top);
        using var image = full.Clone(crop, PixelFormat.Format24bppRgb);
        image.Save(Path.Combine(output, name + ".png"), ImageFormat.Png);
        Console.WriteLine($"{name}.png {image.Width}x{image.Height}");
    }
}
finally
{
    if (!app.HasExited) app.Kill();
}

static object WaitFor(Func<object?> probe, string what)
{
    var clock = Stopwatch.StartNew();
    while (clock.Elapsed < TimeSpan.FromSeconds(60))
    {
        if (probe() is { } found) return found;
        Thread.Sleep(250);
    }
    throw new TimeoutException($"Not found in the app after 60 seconds: {what}");
}

// Text inside WPF templates only shows up in the raw automation tree, so walk that.
static AutomationElement Find(AutomationElement root, string text, bool last = false) =>
    (AutomationElement)WaitFor(() =>
    {
        try
        {
            var request = new CacheRequest { TreeFilter = Automation.RawViewCondition };
            using (request.Activate())
            {
                var all = root.FindAll(TreeScope.Descendants, new PropertyCondition(AutomationElement.NameProperty, text))
                    .Cast<AutomationElement>()
                    .Where(e => !e.Current.IsOffscreen && !e.Current.BoundingRectangle.IsEmpty).ToList();
                return last ? all.LastOrDefault() : all.FirstOrDefault();
            }
        }
        catch (ElementNotAvailableException) { return null; }
    }, text);

internal static class Native
{
    [StructLayout(LayoutKind.Sequential)]
    public struct Rect { public int Left, Top, Right, Bottom; }

    [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(nint value);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr window, out Rect rect);
    [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr window, IntPtr hdc, uint flags);
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] public static extern void mouse_event(uint flags, uint x, uint y, uint data, nuint extra);
    [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out Rect value, int size);
}
