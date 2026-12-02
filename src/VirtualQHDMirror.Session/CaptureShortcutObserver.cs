using System;
using System.Runtime.InteropServices;

namespace VirtualQHDMirror.Session;

/// <summary>Observe only the system capture shortcut; never swallow or replay keys.
/// No key history, text, or other keyboard input is recorded.</summary>
internal sealed class CaptureShortcutObserver : IDisposable
{
    private readonly IntPtr _window;
    private readonly HookProc _callback;
    private IntPtr _hook;
    private long _lastSignal = -1000;

    public CaptureShortcutObserver(IntPtr window)
    {
        _window = window;
        _callback = Observe;
        _hook = SetWindowsHookExW(13 /* WH_KEYBOARD_LL */, _callback,
            GetModuleHandleW(null), 0);
        SessionDiagnostics.Write(_hook == IntPtr.Zero
            ? $"CaptureInput shortcut observer unavailable: {Marshal.GetLastWin32Error()}"
            : "CaptureInput shortcut observer active (Win+Shift+S, plain PrintScreen).");
    }

    private IntPtr Observe(int code, IntPtr message, IntPtr data)
    {
        // Keep the hook short; UI thread handles all state/desktop/clip checks.
        if (code >= 0 && data != IntPtr.Zero &&
            (message.ToInt64() == 0x100 || message.ToInt64() == 0x104))
        {
            var vk = Marshal.ReadInt32(data);
            var windows = Down(0x5B) || Down(0x5C);
            var shift = Down(0x10);
            var ctrl = Down(0x11);
            var alt = Down(0x12);
            var flags = Marshal.ReadInt32(data, 8);
            var capture = (flags & 0x10) == 0 && !ctrl && !alt &&
                ((vk == 0x53 && windows && shift) ||
                 (vk == 0x2C && !windows && !shift));
            var now = Environment.TickCount64;
            if (capture && now - _lastSignal >= 500)
            {
                _lastSignal = now;
                PostMessageW(_window, MirrorSessionForm.WmCaptureShortcut, IntPtr.Zero, IntPtr.Zero);
            }
        }
        return CallNextHookEx(_hook, code, message, data);
    }

    private static bool Down(int vk) => (GetAsyncKeyState(vk) & 0x8000) != 0;

    public void Dispose()
    {
        if (_hook == IntPtr.Zero) return;
        UnhookWindowsHookEx(_hook);
        _hook = IntPtr.Zero;
    }

    private delegate IntPtr HookProc(int code, IntPtr message, IntPtr data);

    [DllImport("user32.dll", SetLastError = true, ExactSpelling = true)]
    private static extern IntPtr SetWindowsHookExW(int id, HookProc callback, IntPtr module, uint threadId);

    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr message, IntPtr data);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWindowsHookEx(IntPtr hook);

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int vk);

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PostMessageW(IntPtr window, int message, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern IntPtr GetModuleHandleW(string? name);
}
