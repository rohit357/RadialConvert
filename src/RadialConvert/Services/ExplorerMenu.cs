using System.Diagnostics;
using System.Runtime.InteropServices;

namespace RadialConvert.Services;

internal static class ExplorerMenu
{
    private const uint InPopupMenu = 0x10;
    private const uint CancelMode = 0x001F;

    [StructLayout(LayoutKind.Sequential)]
    private struct GuiThreadInfo
    {
        public int Size;
        public uint Flags;
        public nint Active, Focus, Capture, MenuOwner, MoveSize, Caret;
        public int Left, Top, Right, Bottom;
    }

    [DllImport("user32")] private static extern uint GetWindowThreadProcessId(nint window, out uint processId);
    [DllImport("user32")] private static extern bool GetGUIThreadInfo(uint thread, ref GuiThreadInfo info);
    [DllImport("user32", EntryPoint = "PostMessageW")] private static extern bool PostMessage(nint window, uint message, nint wParam, nint lParam);

    private static nint PopupOwner(uint thread)
    {
        var info = new GuiThreadInfo { Size = Marshal.SizeOf<GuiThreadInfo>() };
        return GetGUIThreadInfo(thread, ref info) && (info.Flags & InPopupMenu) != 0 ? info.MenuOwner : 0;
    }

    public static async Task<bool> DismissAsync()
    {
        // Thread zero queries the foreground input queue. Usually Explorer has already closed the menu.
        var owner = PopupOwner(0);
        if (owner == 0) return true;
        uint thread = GetWindowThreadProcessId(owner, out uint pid);
        if (thread == 0) return true;
        try
        {
            using var process = Process.GetProcessById((int)pid);
            if (!string.Equals(process.ProcessName, "explorer", StringComparison.OrdinalIgnoreCase)) return true;
        }
        catch (ArgumentException) { return true; } // The owner exited during the handoff.

        if (PopupOwner(thread) != owner) return true;
        PostMessage(owner, CancelMode, 0, 0);
        var elapsed = Stopwatch.StartNew();
        while (PopupOwner(thread) == owner)
        {
            if (elapsed.Elapsed >= TimeSpan.FromSeconds(1)) return false;
            await Task.Delay(15);
        }
        return true;
    }
}
