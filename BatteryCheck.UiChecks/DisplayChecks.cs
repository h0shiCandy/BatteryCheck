using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using BatteryCheck.Desktop;

internal static class DisplayChecks
{
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("Display check failed: " + message);
    }

    internal static void Run()
    {
        var primary = new DisplayInfo("A", "디스플레이 1", true, new Rect(0, 0, 1920, 1080), new Rect(0, 0, 1920, 1040));
        var left = new DisplayInfo("B", "디스플레이 2", false, new Rect(-1280, -120, 1280, 1024), new Rect(-1240, -120, 1240, 1024));
        var above = new DisplayInfo("C", "디스플레이 3", false, new Rect(0, -1080, 1920, 1080), new Rect(0, -1080, 1920, 1080));
        var saved = new WidgetSettings();
        Check(!saved.LockToDisplay && saved.ScalePercent == 100, "free movement and normal size by default");
        saved.LockToDisplay = true;
        saved.DisplayId = left.Id;
        Check(!saved.ValidateDisplay([primary, left]) && saved.LockToDisplay, "existing monitor");
        Check(saved.ValidateDisplay([primary, above]) && !saved.LockToDisplay && saved.DisplayId == "", "unplugged target");
        saved.LockToDisplay = true;
        saved.DisplayId = primary.Id;
        Check(saved.ValidateDisplay([primary]) && !saved.LockToDisplay, "single display");
        Check(!saved.ValidateDisplay([primary, left]) && !saved.LockToDisplay, "reconnecting preserves free movement");

        Check(WidgetPlacement.Constrain(new Rect(-1300, -150, 350, 220), left.WorkArea) == new Rect(-1240, -120, 350, 220),
            "negative origin and left taskbar");
        Check(WidgetPlacement.Constrain(new Rect(1920, 50, 400, 310), above.WorkArea) == new Rect(1520, -310, 400, 310),
            "second display above primary");
        Check(WidgetPlacement.Constrain(new Rect(120, 1010, 420, 300), primary.WorkArea) == new Rect(120, 740, 420, 300),
            "growth near bottom taskbar");
        Check(WidgetPlacement.Constrain(new Rect(0, 0, 3000, 2000), left.WorkArea) == left.WorkArea, "oversized window");
        var across = new Rect(-150, 0, 342, 180);
        Check(WidgetPlacement.IsCovered(across, [primary, left]) && !WidgetPlacement.IsCovered(across, [primary, above]),
            "spanning two displays versus missing monitor");
        Console.WriteLine("Display validation and placement checks passed.");
    }

    internal static void Live(MainWindow window)
    {
        Check(window.Opacity == 0 && !window.ShowInTaskbar, "a dedicated hidden test window is required");
        var placement = window.Placement;
        var handle = new WindowInteropHelper(window).Handle;
        var original = new WidgetSettings { ScalePercent = (int)Math.Round(window.WidgetScale.ScaleX * 100) };
        placement.Capture(original);
        var screens = WidgetPlacement.Screens();
        var current = placement.Current() ?? throw new InvalidOperationException("No display for test widget.");
        try
        {
            var draft = original.Copy();
            foreach (var percent in new[] { WidgetSettings.MinScale, WidgetSettings.MaxScale, 100 })
            {
                draft.ScalePercent = percent;
                placement.Apply(draft);
                var limit = current.WorkArea.Width / VisualTreeHelper.GetDpi(window).DpiScaleX;
                var width = Math.Min(342 * percent / 100d, limit);
                Check(Math.Abs(window.Width - width) <= 1 && Math.Abs(window.WidgetScale.ScaleY * 342 - width) < .1,
                    $"size at {percent}%");
            }
            if (screens.Count < 2)
            {
                Console.WriteLine("Live scaling passed, only one monitor available.");
                return;
            }
            var other = screens.First(s => s.Id != current.Id);
            draft.LockToDisplay = true;
            draft.DisplayId = other.Id;
            placement.Apply(draft);
            Check(placement.Current()?.Id == other.Id && other.WorkArea.Contains(Frame(handle)), "selected display");
            Move(handle, other.WorkArea.TopLeft);
            Check(Frame(handle).TopLeft == other.WorkArea.TopLeft, "free movement inside the selected display");
            Move(handle, current.WorkArea.TopLeft);
            Check(other.WorkArea.Contains(Frame(handle)), "blocked crossing between monitors");
            Move(handle, other.Bounds.BottomRight);
            Check(other.WorkArea.Contains(Frame(handle)), "bottom and right limits");
            Move(handle, other.Bounds.TopLeft - new Vector(300, 300));
            Check(other.WorkArea.Contains(Frame(handle)), "top and left limits");
            placement.Capture(draft);
            draft.LockToDisplay = false;
            placement.Apply(draft);
            Move(handle, current.WorkArea.TopLeft);
            Check(placement.Current()?.Id == current.Id, "crossing monitors after unlock");
            Console.WriteLine($"Live widget sizing, lock and unlock passed on {screens.Count} displays.");
        }
        finally
        {
            placement.Apply(original);
        }
    }

    private static Rect Frame(nint hwnd)
    {
        Check(GetWindowRect(hwnd, out var r), "read live window rectangle");
        return new Rect(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top);
    }

    private static void Move(nint hwnd, Point point)
    {
        const uint noSize = 1, noZOrder = 4, noActivate = 16;
        Check(SetWindowPos(hwnd, 0, (int)point.X, (int)point.Y, 0, 0, noSize | noZOrder | noActivate), "move test widget");
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect { public int Left, Top, Right, Bottom; }

    [DllImport("user32.dll")] private static extern bool GetWindowRect(nint hwnd, out NativeRect rect);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(nint hwnd, nint after, int x, int y, int cx, int cy, uint flags);
}
