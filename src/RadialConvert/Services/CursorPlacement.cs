using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace RadialConvert.Services;

internal static class CursorPlacement
{
    [StructLayout(LayoutKind.Sequential)]
    private struct Point { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)]
    private struct Rect { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo { public int Size; public Rect Monitor, Work; public uint Flags; }

    [DllImport("user32")] private static extern bool GetCursorPos(out Point point);
    [DllImport("user32")] private static extern nint MonitorFromPoint(Point point, uint flags);
    [DllImport("user32", CharSet = CharSet.Unicode)] private static extern bool GetMonitorInfo(nint monitor, ref MonitorInfo info);
    [DllImport("shcore")] private static extern int GetDpiForMonitor(nint monitor, int type, out uint dpiX, out uint dpiY);
    [DllImport("user32")] private static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);

    [DllImport("user32")] private static extern nint MonitorFromWindow(nint window, uint flags);
    public static void Dock(Window window)
    {
        var handle = new WindowInteropHelper(window).Handle;
        nint monitor = MonitorFromWindow(handle, 2);
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        if (!GetMonitorInfo(monitor, ref info)) return;
        if (GetDpiForMonitor(monitor, 0, out uint dpi, out _) != 0) dpi = 96;
        int width = (int)Math.Ceiling(window.Width * dpi / 96);
        int height = (int)Math.Ceiling(window.Height * dpi / 96);
        SetWindowPos(handle, 0, info.Work.Right - width - 12, info.Work.Bottom - height - 12, width, height, 0x0014);
    }

    public static void Place(Window window)
    {
        if (!GetCursorPos(out var cursor)) return;
        nint monitor = MonitorFromPoint(cursor, 2);
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        if (!GetMonitorInfo(monitor, ref info)) return;
        if (GetDpiForMonitor(monitor, 0, out uint dpi, out _) != 0) dpi = 96;
        var area = info.Work;
        int size = Math.Min((int)Math.Ceiling(window.Width * dpi / 96),
            Math.Min(area.Right - area.Left, area.Bottom - area.Top));
        int x = Math.Clamp(cursor.X - size / 2, area.Left, area.Right - size);
        int y = Math.Clamp(cursor.Y - size / 2, area.Top, area.Bottom - size);
        SetWindowPos(new WindowInteropHelper(window).Handle, 0, x, y, size, size, 0x0014);
    }
}
