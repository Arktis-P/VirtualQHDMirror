using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace VirtualQHDMirror.Session;

/// <summary>
/// Recognizes known Windows capture-selection windows, not arbitrary
/// foreground apps or the Snipping Tool editor. Window signatures are
/// heuristics, not a stable Microsoft API contract.
/// </summary>
internal sealed class CaptureOverlayProbe
{
    private IntPtr _lastForeground;
    private uint _lastPid;
    private string _lastProcess = "";
    private long _nextEnumeration;
    private IntPtr _lastOverlay;

    public bool TryFindOverlay(long now, bool shortcutPending, out string reason)
    {
        var foreground = GetForegroundWindow();
        if (foreground != IntPtr.Zero)
        {
            GetWindowThreadProcessId(foreground, out var pid);
            if (foreground != _lastForeground || pid != _lastPid)
            {
                _lastForeground = foreground;
                _lastPid = pid;
                _lastProcess = ProcessName(pid);
                if (shortcutPending)
                    SessionDiagnostics.Write($"CaptureInput foreground candidate: {_lastProcess}/{ClassName(foreground)}");
            }
            if (IsShown(foreground) &&
                (IsHost(_lastProcess) ||
                 (IsCaptureProcess(_lastProcess) &&
                  (IsOverlayClass(ClassName(foreground)) ||
                   LooksLikeCaptureSurface(foreground)))))
            {
                reason = $"{_lastProcess}/{ClassName(foreground)}";
                return true;
            }
        }

        if (_lastOverlay != IntPtr.Zero && IsKnownOverlay(_lastOverlay, out reason))
            return true;
        _lastOverlay = IntPtr.Zero;

        if (now >= _nextEnumeration)
        {
            _nextEnumeration = now + 200;
            // Some builds keep the selection overlay visible without giving it
            // foreground focus. Only scan for specific classes and known hosts.
            EnumWindows((window, parameter) =>
            {
                if (!IsKnownOverlay(window, out _)) return true;
                _lastOverlay = window;
                return false;
            }, IntPtr.Zero);
            if (_lastOverlay != IntPtr.Zero && IsKnownOverlay(_lastOverlay, out reason))
                return true;
        }

        reason = "";
        return false;
    }

    private static bool IsKnownOverlay(IntPtr window, out string reason)
    {
        reason = "";
        if (!IsShown(window)) return false;
        var cls = ClassName(window);
        // Cheap shape/class filter before process inspection.
        var namedOverlay = IsOverlayClass(cls);
        if (!namedOverlay && !LooksLikeCaptureSurface(window)) return false;
        GetWindowThreadProcessId(window, out var pid);
        var process = ProcessName(pid);
        if (!IsCaptureProcess(process)) return false;
        if (!namedOverlay && !LooksLikeCaptureSurface(window)) return false;
        reason = $"{process}/{cls}";
        return true;
    }

    private static bool IsHost(string name) =>
        name.Equals("ScreenClippingHost", StringComparison.OrdinalIgnoreCase);

    private static bool IsCaptureProcess(string name) =>
        IsHost(name) ||
        name.Equals("SnippingTool", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("ScreenSketch", StringComparison.OrdinalIgnoreCase);

    private static bool IsOverlayClass(string name) =>
        name.Contains("SnipOverlay", StringComparison.OrdinalIgnoreCase) ||
        name.Contains("ScreenClipping", StringComparison.OrdinalIgnoreCase);

    private static bool LooksLikeCaptureSurface(IntPtr window)
    {
        // Version-independent secondary heuristic for non-activating popup
        // windows. Exclude normal/maximized editors with standard captions.
        var style = unchecked((uint)GetWindowLongW(window, -16));
        var exStyle = unchecked((uint)GetWindowLongW(window, -20));
        if ((style & 0x00C00000u) != 0 || // WS_CAPTION
            ((style & 0x80000000u) == 0 &&
             (exStyle & 0x08000000u) == 0)) return false;
        if (!GetWindowRect(window, out var rect)) return false;
        var monitor = MonitorFromWindow(window, 2);
        if (monitor == IntPtr.Zero) return false;
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        if (!GetMonitorInfoW(monitor, ref info)) return false;
        var width = Math.Max(0, Math.Min(rect.Right, info.Monitor.Right) -
            Math.Max(rect.Left, info.Monitor.Left));
        var height = Math.Max(0, Math.Min(rect.Bottom, info.Monitor.Bottom) -
            Math.Max(rect.Top, info.Monitor.Top));
        return width >= (info.Monitor.Right - info.Monitor.Left) * 0.9 &&
            height >= (info.Monitor.Bottom - info.Monitor.Top) * 0.9;
    }

    private static bool IsShown(IntPtr window)
    {
        if (!IsWindowVisible(window) || !GetWindowRect(window, out var rect) ||
            rect.Right <= rect.Left || rect.Bottom <= rect.Top)
            return false;

        const int dwmwaCloaked = 14;
        return DwmGetWindowAttribute(window, dwmwaCloaked, out var cloaked, sizeof(int)) != 0 ||
            cloaked == 0;
    }

    private static string ProcessName(uint pid)
    {
        if (pid == 0 || pid > int.MaxValue) return "";
        try
        {
            using var process = Process.GetProcessById((int)pid);
            return process.ProcessName;
        }
        catch
        {
            return "";
        }
    }

    private static string ClassName(IntPtr window)
    {
        var buffer = new StringBuilder(256);
        return GetClassNameW(window, buffer, buffer.Capacity) > 0 ? buffer.ToString() : "";
    }

    private delegate bool EnumWindowsProc(IntPtr window, IntPtr parameter);

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left, Top, Right, Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public int Size;
        public Rect Monitor, Work;
        public uint Flags;
    }

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern int GetWindowLongW(IntPtr window, int index);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr window, uint flags);

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfoW(IntPtr monitor, ref MonitorInfo info);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr window, out uint pid);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int GetClassNameW(IntPtr window, StringBuilder name, int maxCount);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowVisible(IntPtr window);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(IntPtr window, out Rect rect);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumWindows(EnumWindowsProc callback, IntPtr parameter);

    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out int value, int size);
}
