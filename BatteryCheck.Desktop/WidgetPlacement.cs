using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]

namespace BatteryCheck.Desktop;

internal sealed record DisplayInfo(string Id, string Name, bool Primary, Rect Bounds, Rect WorkArea)
{
    internal string Number => new(Name.Where(char.IsDigit).ToArray());
}

// Keep all monitor and HWND coordinates in the same Win32 pixel space. Only
// convert at the boundary with WPF layout and the saved window coordinates.
internal sealed class WidgetPlacement(MainWindow window) : IDisposable
{
    private const uint NoSize = 1, NoMove = 2, NoZOrder = 4, NoActivate = 16;
    private HwndSource? source;
    private IReadOnlyList<DisplayInfo> displays = [];
    private Rect? lockedArea;
    private double requestedScale = 1;
    private bool applying, refreshQueued;

    internal event Action? ScreensChanged;

    internal static IReadOnlyList<DisplayInfo> Screens()
    {
        var screens = new List<DisplayInfo>();
        EnumDisplayMonitors(0, 0, (monitor, _, _, _) =>
        {
            var data = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
            if (!GetMonitorInfo(monitor, ref data) || data.Bounds.Rect.IsEmpty ||
                screens.Any(d => d.Bounds == data.Bounds.Rect)) return true;

            // The GDI display number can change when the user rearranges cables.
            // Prefer the monitor's interface ID for persisted selections.
            const uint getInterfaceName = 1;
            var device = new DisplayDevice { Size = Marshal.SizeOf<DisplayDevice>() };
            var id = EnumDisplayDevices(data.Name, 0, ref device, getInterfaceName) &&
                     !string.IsNullOrEmpty(device.Id) && screens.All(s => s.Id != device.Id)
                ? device.Id : data.Name;
            var number = new string(data.Name.Where(char.IsDigit).ToArray());
            if (number.Length == 0) number = (screens.Count + 1).ToString();
            var area = data.Work.Rect;
            screens.Add(new(id, Loc.F("ScDisplay", number), (data.Flags & 1) != 0, data.Bounds.Rect,
                area.IsEmpty ? data.Bounds.Rect : area));
            return true;
        }, 0);
        return screens.OrderBy(d => d.Number.Length).ThenBy(d => d.Number).ToArray();
    }

    internal void Attach()
    {
        if (source != null) return;
        displays = Screens();
        source = HwndSource.FromHwnd(new WindowInteropHelper(window).Handle);
        source?.AddHook(WindowMessage);
    }

    internal DisplayInfo? Current()
    {
        if (source == null || !GetWindowRect(source.Handle, out var frame)) return null;
        return displays.MaxBy(d =>
        {
            var overlap = Rect.Intersect(frame.Rect, d.Bounds);
            return overlap.IsEmpty ? 0 : overlap.Width * overlap.Height;
        });
    }

    internal void Capture(WidgetSettings settings)
    {
        if (source == null || !GetWindowRect(source.Handle, out var frame)) return;
        var dpi = VisualTreeHelper.GetDpi(window);
        settings.Left = frame.Left / dpi.DpiScaleX;
        settings.Top = frame.Top / dpi.DpiScaleY;
    }

    internal void Apply(WidgetSettings settings, bool resetPosition = false)
    {
        if (applying || source == null || displays.Count == 0) return;
        applying = true;
        try
        {
            requestedScale = Math.Clamp(settings.ScalePercent, WidgetSettings.MinScale, WidgetSettings.MaxScale) / 100d;
            var dpi = VisualTreeHelper.GetDpi(window);
            var left = Math.Round((settings.Left ?? double.NaN) * dpi.DpiScaleX);
            var top = Math.Round((settings.Top ?? double.NaN) * dpi.DpiScaleY);
            var grip = new Point(left + 65 * requestedScale * dpi.DpiScaleX,
                                 top + 24 * requestedScale * dpi.DpiScaleY);
            var previous = resetPosition ? null : displays.FirstOrDefault(d => d.Bounds.Contains(grip));
            var selected = settings.LockToDisplay && displays.Count > 1
                ? displays.FirstOrDefault(d => d.Id == settings.DisplayId) : null;
            var target = selected ?? previous ?? displays.FirstOrDefault(d => d.Primary) ?? displays[0];
            lockedArea = selected?.WorkArea;
            Resize(target.WorkArea);
            window.UpdateLayout();
            if (!GetWindowRect(source.Handle, out var frame)) return;

            var area = target.WorkArea;
            if (previous != target)
            {
                // Reset, missing display or a newly selected output.
                left = area.Right - frame.Rect.Width - Math.Round(20 * dpi.DpiScaleX);
                top = area.Top + Math.Round(20 * dpi.DpiScaleY);
            }
            var desired = new Rect(left, top, frame.Rect.Width, frame.Rect.Height);
            // A user may intentionally straddle adjacent displays in free mode.
            // Keep that position when reopening the options dialog or restarting.
            var placed = selected == null && previous != null && IsCovered(desired, displays)
                ? desired : Constrain(desired, area);
            if (frame.Left != placed.Left || frame.Top != placed.Top)
                SetWindowPos(source.Handle, 0, (int)placed.Left, (int)placed.Top, 0, 0,
                    NoSize | NoZOrder | NoActivate);
        }
        finally { applying = false; }
    }

    private void Resize(Rect area)
    {
        var dpi = VisualTreeHelper.GetDpi(window);
        double scale = Math.Min(requestedScale, area.Width / dpi.DpiScaleX / 342);
        window.WidgetScale.ScaleX = window.WidgetScale.ScaleY = scale;
        window.Width = 342 * scale;
        window.MaxHeight = Math.Min(740 * scale, Math.Max(1, area.Height / dpi.DpiScaleY - 48));
    }

    internal static Rect Constrain(Rect proposed, Rect workArea)
    {
        double width = Math.Min(proposed.Width, workArea.Width);
        double height = Math.Min(proposed.Height, workArea.Height);
        return new Rect(Math.Clamp(proposed.Left, workArea.Left, workArea.Right - width),
                        Math.Clamp(proposed.Top, workArea.Top, workArea.Bottom - height),
                        width, height);
    }

    internal static bool IsCovered(Rect frame, IReadOnlyList<DisplayInfo> screens)
    {
        double visible = 0;
        foreach (var screen in screens)
        {
            var overlap = Rect.Intersect(frame, screen.Bounds);
            if (!overlap.IsEmpty) visible += overlap.Width * overlap.Height;
        }
        return visible >= frame.Width * frame.Height;
    }

    private nint WindowMessage(nint hwnd, int message, nint wParam, nint lParam, ref bool handled)
    {
        const int displayChange = 0x7E, settingChange = 0x1A, setWorkArea = 0x2F;
        const int dpiChanged = 0x2E0, exitSizeMove = 0x232, moving = 0x216, positionChanging = 0x46;
        if (message == displayChange || message == settingChange && wParam == setWorkArea)
            QueueScreenRefresh();
        else if (message is dpiChanged or exitSizeMove)
        {
            // WPF processes the DPI message after hooks have run. Don't restore
            // the saved position here, especially in the middle of a free drag.
            window.Dispatcher.InvokeAsync(() =>
            {
                if (source != null && Current() is { } current) Resize(lockedArea ?? current.WorkArea);
            }, DispatcherPriority.Loaded);
        }
        else if (lockedArea is Rect area && lParam != 0)
        {
            if (message == moving)
            {
                var proposed = Marshal.PtrToStructure<NativeRect>(lParam).Rect;
                if (proposed.IsEmpty) return 0;
                Marshal.StructureToPtr(new NativeRect(Constrain(proposed, area)), lParam, false);
                handled = true;
                return 1;
            }
            if (message == positionChanging) LimitPosition(hwnd, lParam, area);
        }
        return 0;
    }

    // WM_MOVING covers the interactive outline. WM_WINDOWPOSCHANGING also
    // catches keyboard moves, system moves and automatic height changes when
    // readings arrive. Adjust before the window reaches another monitor.
    private static void LimitPosition(nint hwnd, nint address, Rect area)
    {
        var p = Marshal.PtrToStructure<WindowPos>(address);
        bool move = (p.Flags & NoMove) == 0, size = (p.Flags & NoSize) == 0;
        if (!move && !size) return;
        NativeRect current = default;
        if ((!move || !size) && !GetWindowRect(hwnd, out current)) return;
        int width = size ? p.Width : current.Right - current.Left;
        int height = size ? p.Height : current.Bottom - current.Top;
        if (width <= 0 || height <= 0) return;
        var proposed = new Rect(move ? p.X : current.Left, move ? p.Y : current.Top, width, height);
        var allowed = Constrain(proposed, area);
        if (proposed == allowed) return;
        if (proposed.Location != allowed.Location)
        {
            p.Flags &= ~NoMove;
            p.X = (int)allowed.Left;
            p.Y = (int)allowed.Top;
        }
        if (proposed.Size != allowed.Size)
        {
            p.Flags &= ~NoSize;
            p.Width = (int)allowed.Width;
            p.Height = (int)allowed.Height;
        }
        Marshal.StructureToPtr(p, address, false);
    }

    private void QueueScreenRefresh()
    {
        if (refreshQueued) return;
        refreshQueued = true;
        window.Dispatcher.InvokeAsync(() =>
        {
            refreshQueued = false;
            if (source == null) return;
            var next = Screens();
            if (next.Count == 0 || displays.SequenceEqual(next)) return;
            displays = next;
            lockedArea = null;
            ScreensChanged?.Invoke();
        }, DispatcherPriority.Loaded);
    }

    public void Dispose()
    {
        source?.RemoveHook(WindowMessage);
        source = null;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left, Top, Right, Bottom;
        public NativeRect(Rect r) => (Left, Top, Right, Bottom) = ((int)r.Left, (int)r.Top, (int)r.Right, (int)r.Bottom);
        public readonly Rect Rect => Right <= Left || Bottom <= Top ? Rect.Empty : new(Left, Top, Right - Left, Bottom - Top);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WindowPos
    {
        public nint Window, InsertAfter;
        public int X, Y, Width, Height;
        public uint Flags;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MonitorInfo
    {
        public int Size;
        public NativeRect Bounds, Work;
        public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DisplayDevice
    {
        public int Size;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Description;
        public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Id;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Key;
    }

    private delegate bool MonitorCallback(nint monitor, nint dc, nint rect, nint data);
    [DllImport("user32.dll")] private static extern bool EnumDisplayMonitors(nint dc, nint clip, MonitorCallback callback, nint data);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool GetMonitorInfo(nint monitor, ref MonitorInfo info);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool EnumDisplayDevices(string name, uint index, ref DisplayDevice device, uint flags);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(nint hwnd, out NativeRect rect);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(nint hwnd, nint after, int left, int top, int width, int height, uint flags);
}
