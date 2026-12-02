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

    public bool TryFindOverlay(long now, out string reason)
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
            }
            if (IsShown(foreground) &&
                (IsHost(_lastProcess) ||
                 (IsCaptureProcess(_lastProcess) && IsOverlayClass(ClassName(foreground)))))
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
        if (!IsOverlayClass(cls)) return false;
        GetWindowThreadProcessId(window, out var pid);
        var process = ProcessName(pid);
        if (!IsCaptureProcess(process)) return false;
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
