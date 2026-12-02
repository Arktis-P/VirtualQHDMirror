using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using VirtualQHDMirror.Core.Displays;
using VirtualQHDMirror.Core.Input;
using VirtualQHDMirror.Core.Rendering;

namespace VirtualQHDMirror.Session;

internal sealed class MirrorSessionForm : Form
{
    internal const string SessionWindowTitle =
        "VirtualQHDMirror .NET Session";

    private const uint WmHotKey = 0x0312;
    internal const int WmCaptureShortcut = 0x8000 + 0x56;

    private const int HotKeyExit = 1;
    private const int HotKeyMode = 4;
    private const int HotKeyCaptureYield = 5;

    private const uint ModAlt = 0x0001;
    private const uint ModControl = 0x0002;

    private const uint VkF9 = 0x78;
    private const uint VkF10 = 0x79;
    private const uint VkF12 = 0x7B;

    private const int WsExNoActivate = 0x08000000;
    private const int WsExToolWindow = 0x00000080;

    private const int DwmwaDisallowPeek = 11;
    private const int DwmwaExcludedFromPeek = 12;

    private const int MinimumFullFrameIntervalMilliseconds = 16;
    private const int BackingGuardPollIntervalMilliseconds = 8;
    private const int CursorPollIntervalMilliseconds = 8;

    private readonly DisplayEndpoint _source;
    private readonly DisplayEndpoint _destination;
    private readonly PixelRect _sourceRect;
    private readonly PixelRect _destinationRect;
    private readonly IReadOnlyList<PixelRect> _logicalMonitorRects;
    private GdiMirrorRenderer _gdiRenderer;
    private D3D11PresentationLoop? _d3dLoop;
    private readonly WindowsPointerInjector _pointer;
    private readonly PortalInputController _portal;
    private readonly System.Windows.Forms.Timer _frameTimer;
    private readonly System.Windows.Forms.Timer _cursorTimer;

    private MirrorRenderMode _renderMode;
    private DateTimeOffset _lastInput =
        DateTimeOffset.UtcNow;

    private int _lastInterval = -1;
    private bool _timerResolutionRaised;
    private bool _cleanupStarted;
    private bool _cursorUpdateDisabled;
    private bool _usingD3D11;
    private int _consecutiveRenderFailures;
    private long _nextGdiRetry;
    private bool _desktopSuspended;
    private bool _releaseClipOnReturn;
    private long _nextDesktopProbe;
    private bool _desktopProbeLogged;
    private readonly CaptureOverlayProbe _captureProbe = new();
    private CaptureShortcutObserver? _captureShortcutObserver;
    private long _captureShortcutUntil;
    private bool _captureYielded;
    private bool _manualCaptureYield;
    private long _captureHoldUntil;
    private long _nextCaptureProbe;
    private long _nextCaptureClipRetry;
    private DateTimeOffset _lastD3DStats =
        DateTimeOffset.UtcNow;

    private string? _lastPointerDiagnosticState;
    private PixelPoint _lastInactivePointer;
    private bool _lastInactivePointerValid;

    public MirrorSessionForm(
        DisplayEndpoint source,
        DisplayEndpoint destination,
        IReadOnlyList<PixelRect> logicalMonitorRects,
        MirrorRenderMode renderMode)
    {
        _source = source ??
            throw new ArgumentNullException(
                nameof(source));

        _destination = destination ??
            throw new ArgumentNullException(
                nameof(destination));

        _renderMode = renderMode;

        _sourceRect =
            new PixelRect(
                source.X,
                source.Y,
                source.Width,
                source.Height);

        _destinationRect =
            new PixelRect(
                destination.X,
                destination.Y,
                destination.Width,
                destination.Height);

        _logicalMonitorRects =
            logicalMonitorRects ??
            throw new ArgumentNullException(
                nameof(logicalMonitorRects));

        _pointer =
            new WindowsPointerInjector();

        _portal =
            new PortalInputController(
                new PortalInputGeometry(
                    _sourceRect,
                    _destinationRect),
                _logicalMonitorRects,
                _pointer,
                message =>
                    SessionDiagnostics.Write(
                        $"CursorDiag portal: {message}"));

        _portal.Activity +=
            Portal_Activity;

        SessionDiagnostics.Write(
            $"Creating renderer for source {source.SourceName}.");

        _gdiRenderer =
            new GdiMirrorRenderer(
                source.SourceName,
                source.X,
                source.Y,
                source.Width,
                source.Height);

        Text = SessionWindowTitle;
        FormBorderStyle =
            FormBorderStyle.None;

        StartPosition =
            FormStartPosition.Manual;

        Bounds = new Rectangle(
            destination.X,
            destination.Y,
            destination.Width,
            destination.Height);

        BackColor = Color.Black;
        TopMost = true;
        ShowInTaskbar = false;
        DoubleBuffered = false;

        _frameTimer =
            new System.Windows.Forms.Timer();

        _frameTimer.Tick +=
            FrameTimer_Tick;

        _cursorTimer =
            new System.Windows.Forms.Timer
            {
                Interval =
                    BackingGuardPollIntervalMilliseconds
            };

        _cursorTimer.Tick +=
            CursorTimer_Tick;

        Shown +=
            MirrorSessionForm_Shown;

        FormClosing +=
            MirrorSessionForm_FormClosing;
    }

    public bool RenderFailureOccurred { get; private set; }

    protected override CreateParams CreateParams
    {
        get
        {
            var parameters =
                base.CreateParams;

            parameters.ExStyle |=
                WsExNoActivate |
                WsExToolWindow;

            return parameters;
        }
    }

    protected override bool ShowWithoutActivation =>
        true;

    protected override void WndProc(
        ref Message message)
    {
        if (message.Msg == WmCaptureShortcut)
        {
            if (!_cleanupStarted && CheckInputDesktop(force: true))
            {
                _captureShortcutUntil = Environment.TickCount64 + 3000;
                SessionDiagnostics.Write("CaptureInput Windows capture shortcut observed; pre-yielding.");
                RefreshCaptureInput(force: true);
            }
            return;
        }

        if (message.Msg == WmHotKey)
        {
            var id =
                message.WParam.ToInt32();

            if (id == HotKeyExit)
            {
                Close();
                return;
            }

            if (id == HotKeyCaptureYield)
            {
                if (CheckInputDesktop(force: true))
                {
                    _manualCaptureYield = !_manualCaptureYield;
                    SessionDiagnostics.Write($"CaptureInput manual={_manualCaptureYield}");
                    RefreshCaptureInput(force: true);
                }
                return;
            }

            if (id == HotKeyMode)
            {
                _renderMode =
                    _renderMode switch
                    {
                        MirrorRenderMode.Adaptive =>
                            MirrorRenderMode.Fixed30,

                        MirrorRenderMode.Fixed30 =>
                            MirrorRenderMode.Fixed60,

                        MirrorRenderMode.Fixed60 =>
                            MirrorRenderMode.Adaptive,

                        _ =>
                            MirrorRenderMode.Adaptive
                    };

                MarkInput();
                return;
            }
        }

        base.WndProc(
            ref message);
    }

    protected override void OnPaintBackground(
        PaintEventArgs e)
    {
        // The frame renderer owns the full destination surface.
    }

    protected override void OnPaint(
        PaintEventArgs e)
    {
        DrawFrame();
    }

    protected override void OnMouseMove(
        MouseEventArgs e)
    {
        if (!CanUsePortalInput()) return;

        MarkInput();

        var local =
            new PixelPoint(
                e.X,
                e.Y);

        _portal.UpdateDestinationLocal(
            local);

        if (!_portal.IsActive)
        {
            if (IsCurrentPointerOnDestination() &&
                _portal.Begin(local))
            {
                BeginPortalCursorPolling();
                TracePointerState(
                    "mouse-move-begin",
                    force: true);
                DrawFrame();
            }
            else
            {
                TracePointerState(
                    "mouse-move-ignored");
            }
        }

        base.OnMouseMove(
            e);
    }

    protected override void OnMouseDown(
        MouseEventArgs e)
    {
        if (!CanUsePortalInput()) return;

        MarkInput();

        var local =
            new PixelPoint(
                e.X,
                e.Y);

        _portal.UpdateDestinationLocal(
            local);

        if (!_portal.IsActive)
        {
            if (IsCurrentPointerOnDestination() &&
                _portal.Begin(local))
            {
                BeginPortalCursorPolling();
                TracePointerState(
                    "mouse-down-begin",
                    force: true);
                DrawFrame();

                if (TryMapMouseButton(
                        e.Button,
                        out var button))
                {
                    _portal.SendButtonDown(
                        button);
                }
            }
            else
            {
                TracePointerState(
                    "mouse-down-ignored");
            }
        }

        base.OnMouseDown(
            e);
    }

    protected override void OnMouseWheel(
        MouseEventArgs e)
    {
        if (!CanUsePortalInput()) return;

        MarkInput();

        var local =
            new PixelPoint(
                e.X,
                e.Y);

        _portal.UpdateDestinationLocal(
            local);

        if (!_portal.IsActive)
        {
            if (IsCurrentPointerOnDestination() &&
                _portal.Begin(local))
            {
                BeginPortalCursorPolling();
                TracePointerState(
                    "mouse-wheel-begin",
                    force: true);
                DrawFrame();

                _portal.SendWheel(
                    e.Delta);
            }
            else
            {
                TracePointerState(
                    "mouse-wheel-ignored");
            }
        }

        base.OnMouseWheel(
            e);
    }

    private bool IsCurrentPointerOnDestination() =>
        _pointer.TryGetCursorPosition(
            out var current) &&
        _destinationRect.Contains(
            current);

    private void TracePointerState(
        string trigger,
        bool force = false)
    {
        if (!_pointer.TryGetCursorPosition(
                out var current))
        {
            if (force)
            {
                SessionDiagnostics.Write(
                    $"CursorDiag state trigger={trigger}; position=unavailable; portal={_portal.IsActive}; blockedEdge={_portal.BlockedEdge}.");
            }

            return;
        }

        var region =
            DescribePointerRegion(
                current);

        var clipText =
            "unavailable";

        var clipMatchesSource =
            false;

        if (_pointer.TryGetClipRect(
                out var clipRect))
        {
            clipText =
                FormatRect(
                    clipRect);

            clipMatchesSource =
                clipRect == _sourceRect;
        }

        var state =
            $"pos={FormatPoint(current)}; region={region}; portal={_portal.IsActive}; blockedEdge={_portal.BlockedEdge}; clip={clipText}; clipMatchesSource={clipMatchesSource}";

        if (!force &&
            string.Equals(
                state,
                _lastPointerDiagnosticState,
                StringComparison.Ordinal))
        {
            return;
        }

        _lastPointerDiagnosticState =
            state;

        SessionDiagnostics.Write(
            $"CursorDiag state trigger={trigger}; {state}");
    }

    private string DescribePointerRegion(
        PixelPoint point)
    {
        if (_sourceRect.Contains(
                point))
        {
            return "BACKING_SOURCE";
        }

        if (_destinationRect.Contains(
                point))
        {
            return "MIRRORED_DESTINATION";
        }

        for (var index = 0;
             index < _logicalMonitorRects.Count;
             index++)
        {
            var rect =
                _logicalMonitorRects[index];

            if (rect == _destinationRect)
            {
                continue;
            }

            if (rect.Contains(
                    point))
            {
                return
                    $"VISIBLE_OTHER[{index}]";
            }
        }

        return "OUTSIDE_ACTIVE_RECTS";
    }

    private static string FormatPoint(
        PixelPoint point) =>
        $"({point.X},{point.Y})";

    private static string FormatRect(
        PixelRect rect) =>
        $"({rect.Left},{rect.Top}) {rect.Width}x{rect.Height}";

    private IEnumerable<string> GetLogicalMonitorDescriptions()
    {
        for (var index = 0;
             index < _logicalMonitorRects.Count;
             index++)
        {
            yield return
                $"[{index}]={FormatRect(_logicalMonitorRects[index])}";
        }
    }

    private void MirrorSessionForm_Shown(
        object? sender,
        EventArgs e)
    {
        SessionDiagnostics.Write(
            $"Session window shown. hwnd=0x{Handle.ToInt64():X}");

        Bounds = new Rectangle(
            _destination.X,
            _destination.Y,
            _destination.Width,
            _destination.Height);

        ApplyDwmIsolation();

        if (NativeMethods.timeBeginPeriod(1) == 0)
        {
            _timerResolutionRaised = true;
        }

        if (!TryAttachD3D11Renderer())
        {
            _gdiRenderer.AttachDestination(
                Handle);
        }

        SessionDiagnostics.Write(
            $"Presentation backend={(_usingD3D11 ? "D3D11/DesktopDuplication/VSync" : "GDI fallback")}; client={ClientSize.Width}x{ClientSize.Height}");

        NativeMethods.RegisterHotKey(
            Handle,
            HotKeyExit,
            ModControl | ModAlt,
            VkF12);

        NativeMethods.RegisterHotKey(
            Handle,
            HotKeyMode,
            ModControl | ModAlt,
            VkF9);

        if (!NativeMethods.RegisterHotKey(
            Handle, HotKeyCaptureYield, ModControl | ModAlt | 0x4000u /* MOD_NOREPEAT */, VkF10))
        {
            SessionDiagnostics.Write("CaptureInput manual Ctrl+Alt+F10 registration failed.");
        }

        _captureShortcutObserver = new CaptureShortcutObserver(Handle);

        ApplyInterval(
            MinimumFullFrameIntervalMilliseconds);

        _frameTimer.Start();
        _cursorTimer.Start();

        SessionDiagnostics.Write(
            $"CursorDiag topology: source={FormatRect(_sourceRect)}; destination={FormatRect(_destinationRect)}; logicalVisible={string.Join(" | ", GetLogicalMonitorDescriptions())}.");

        SessionDiagnostics.Write(
            "Logical pointer topology guard started; backing source is hidden from normal cursor traversal.");

        TracePointerState(
            "session-shown",
            force: true);
    }

    private void MirrorSessionForm_FormClosing(
        object? sender,
        FormClosingEventArgs e)
    {
        Cleanup();
    }

    private void FrameTimer_Tick(
        object? sender,
        EventArgs e)
    {
        if (!CheckInputDesktop()) return;
        AdjustInterval();

        if (_usingD3D11)
        {
            if (!EnsureD3D11Healthy())
            {
                DrawFrame();
                return;
            }

            if (_portal.IsActive)
            {
                MaybeLogD3D11Stats();
                return;
            }

            _d3dLoop?.RequestFrame();
            MaybeLogD3D11Stats();
            return;
        }

        DrawFrame();
    }

    private void CursorTimer_Tick(
        object? sender,
        EventArgs e)
    {
        if (_cleanupStarted)
        {
            _cursorTimer.Stop();
            return;
        }

        if (!CanUsePortalInput()) return;

        TracePointerState(
            "cursor-poll");

        if (!_portal.IsActive)
        {
            if (_cursorTimer.Interval !=
                BackingGuardPollIntervalMilliseconds)
            {
                _cursorTimer.Interval =
                    BackingGuardPollIntervalMilliseconds;
            }

            if (TryBeginExternalDragBridge())
            {
                return;
            }

            if (_portal.RedirectBackingSourceIfInactive())
            {
                SessionDiagnostics.Write(
                    "Pointer entered the hidden backing source outside Portal mode; redirected to the mirrored destination.");

                TracePointerState(
                    "guard-redirect",
                    force: true);

                RememberInactivePointer();
            }

            return;
        }

        var portalState =
            _portal.Update();

        if (portalState !=
            PortalUpdateState.Active)
        {
            SessionDiagnostics.Write(
                $"Portal transition completed with state={portalState}.");

            TracePointerState(
                $"portal-{portalState}",
                force: true);

            _cursorTimer.Interval =
                BackingGuardPollIntervalMilliseconds;

            _lastInactivePointerValid =
                false;

            if (_usingD3D11)
            {
                _d3dLoop?.SetContinuous(
                    false);
            }

            DrawFrame();
            return;
        }

        if (_usingD3D11)
        {
            if (!EnsureD3D11Healthy())
            {
                DrawFrame();
                return;
            }

            MaybeLogD3D11Stats();
            return;
        }

        if (_cursorUpdateDisabled)
        {
            return;
        }

        try
        {
            _gdiRenderer.RenderCursorUpdate(
                ClientSize.Width,
                ClientSize.Height);
        }
        catch (Exception exception)
        {
            _cursorUpdateDisabled = true;

            SessionDiagnostics.Write(
                $"Cursor-only update disabled after an error; Portal polling remains active: {exception.Message}");

            DrawFrame();
        }
    }

    private void DrawFrame()
    {
        if (_cleanupStarted ||
            ClientSize.Width <= 0 ||
            ClientSize.Height <= 0 ||
            !CheckInputDesktop())
        {
            return;
        }

        if (_usingD3D11)
        {
            if (EnsureD3D11Healthy())
            {
                _d3dLoop?.RequestFrame();
                MaybeLogD3D11Stats();
                _consecutiveRenderFailures = 0;
                return;
            }
        }

        if (Environment.TickCount64 < _nextGdiRetry) return;

        GdiRenderFrameResult result;

        try
        {
            if (_consecutiveRenderFailures > 0)
            {
                RecreateGdiRenderer();
            }

            result =
                _gdiRenderer.RenderFrame(
                    ClientSize.Width,
                    ClientSize.Height,
                    suppressCursor: _captureYielded);
        }
        catch (Exception exception)
        {
            RegisterRenderFailure($"hr=0x{exception.HResult:X8}; {exception.Message}");
            return;
        }

        if (!result.Success)
        {
            RegisterRenderFailure($"nativeError={result.NativeError}");
            return;
        }

        if (_consecutiveRenderFailures > 0)
            SessionDiagnostics.Write("CaptureRecovery GDI restored.");
        _consecutiveRenderFailures = 0;
        _nextGdiRetry = 0;
    }

    private void RecreateGdiRenderer()
    {
        var replacement = new GdiMirrorRenderer(
            _source.SourceName, _source.X, _source.Y, _source.Width, _source.Height);
        try
        {
            replacement.AttachDestination(Handle);
        }
        catch
        {
            replacement.Dispose();
            throw;
        }
        var old = _gdiRenderer;
        _gdiRenderer = replacement;
        old.Dispose();
        _cursorUpdateDisabled = false;
    }

    private void RegisterRenderFailure(string reason = "fallback activation failed")
    {
        if (!CheckInputDesktop()) return;
        _consecutiveRenderFailures++;
        var delay = Math.Min(5000, 250 << Math.Min(_consecutiveRenderFailures - 1, 5));
        _nextGdiRetry = Environment.TickCount64 + delay;
        SessionDiagnostics.Write(
            $"CaptureRecovery GDI failure={_consecutiveRenderFailures}; delayMs={delay}; {reason}");

        // Preserve the existing permanent-failure guard, but no longer count
        // five adjacent timer ticks as five independent attempts.
        if (_consecutiveRenderFailures < 6) return;

        RenderFailureOccurred = true;
        SessionDiagnostics.Write("Repeated GDI recovery failures on active desktop; closing session.");
        Close();
    }

    private bool CheckInputDesktop(bool force = false)
    {
        var now = Environment.TickCount64;
        if (!force && now < _nextDesktopProbe) return !_desktopSuspended;
        _nextDesktopProbe = now + 100;

        var desktop = NativeMethods.GetThreadDesktop(NativeMethods.GetCurrentThreadId());
        if (desktop == IntPtr.Zero ||
            !NativeMethods.GetUserObjectInformationW(desktop, 6 /* UOI_IO */,
                out var receivesInput, sizeof(int), out _))
        {
            if (!_desktopProbeLogged)
            {
                _desktopProbeLogged = true;
                SessionDiagnostics.Write($"CaptureRecovery desktop probe unavailable: {Marshal.GetLastWin32Error()}");
            }
            // Do not infer a switch from a failed probe.
            return !_desktopSuspended;
        }

        if (receivesInput == 0)
        {
            if (!_desktopSuspended)
            {
                _desktopSuspended = true;
                _captureShortcutUntil = 0;
                _captureHoldUntil = 0;
                _releaseClipOnReturn = _portal.SuspendWithoutWarp();
                _d3dLoop?.SetContinuous(false);
                _d3dLoop?.SetSuspended(true);
                SessionDiagnostics.Write("CaptureRecovery input desktop suspended.");
            }
            return false;
        }

        if (_desktopSuspended)
        {
            _desktopSuspended = false;
            if (_releaseClipOnReturn &&
                _pointer.TryGetClipRect(out var clip) && clip == _sourceRect)
            {
                _pointer.ReleaseClip();
            }
            _releaseClipOnReturn = false;
            _consecutiveRenderFailures = 0;
            _nextGdiRetry = 0;
            _lastInactivePointerValid = false;
            _d3dLoop?.SetSuspended(false);
            _nextCaptureProbe = 0;
            _d3dLoop?.RequestFrame();
            SessionDiagnostics.Write("CaptureRecovery input desktop resumed.");
        }

        return true;
    }

    private bool CanUsePortalInput()
    {
        if (_cleanupStarted || !CheckInputDesktop()) return false;
        RefreshCaptureInput();
        return !_captureYielded;
    }

    private void RefreshCaptureInput(bool force = false)
    {
        var now = Environment.TickCount64;
        if (force || now >= _nextCaptureProbe)
        {
            _nextCaptureProbe = now + 50;
            if (_captureProbe.TryFindOverlay(now, now < _captureShortcutUntil, out var reason))
            {
                if (_captureHoldUntil <= now)
                    SessionDiagnostics.Write($"CaptureInput overlay detected: {reason}");
                _captureHoldUntil = now + 500;
                // After a verified overlay appears, use its lifetime rather
                // than the initial shortcut grace period.
                _captureShortcutUntil = 0;
            }
        }

        var requested = _manualCaptureYield ||
            now < _captureHoldUntil || now < _captureShortcutUntil;
        if (!requested && _captureYielded &&
            _pointer.IsAnyButtonDown())
        {
            // Never reacquire input in the middle of the capture selection drag.
             requested = true;
        }

        if (requested && !_captureYielded)
        {
            _captureYielded = true;
            _lastInactivePointerValid = false;
            _d3dLoop?.SetContinuous(false);
            _d3dLoop?.SetCursorSuppressed(true);
            SessionDiagnostics.Write("CaptureInput yielded; Portal, backing guard and drag bridge paused.");
            MarkInput();
        }

        if (requested && _captureYielded && now >= _nextCaptureClipRetry)
        {
            _nextCaptureClipRetry = now + 250;
            if (_portal.IsActive)
                _portal.YieldToDesktop();
            else if (_pointer.TryGetCursorPosition(out var position) &&
                     _sourceRect.Contains(position))
                _portal.RedirectBackingSourceIfInactive();
        }

        if (!requested && _captureYielded)
        {
            _captureYielded = false;
            _lastInactivePointerValid = false;
            _d3dLoop?.SetCursorSuppressed(false);
            if (_portal.IsActive)
                BeginPortalCursorPolling();
            SessionDiagnostics.Write("CaptureInput resumed; normal Portal entry enabled.");
            MarkInput();
        }
    }

    private void AdjustInterval()
    {
        var idleTime =
            DateTimeOffset.UtcNow -
            _lastInput;

        var requestedInterval =
            MirrorFrameTimingPolicy
                .GetIntervalMilliseconds(
                    _renderMode,
                    idleTime);

        ApplyInterval(
            Math.Max(
                MinimumFullFrameIntervalMilliseconds,
                requestedInterval));
    }

    private void ApplyInterval(
        int milliseconds)
    {
        milliseconds =
            Math.Max(
                4,
                milliseconds);

        if (_lastInterval ==
            milliseconds)
        {
            return;
        }

        _lastInterval =
            milliseconds;

        _frameTimer.Interval =
            milliseconds;
    }

    private void MarkInput()
    {
        _lastInput =
            DateTimeOffset.UtcNow;

        if (_renderMode ==
            MirrorRenderMode.Adaptive)
        {
            ApplyInterval(
                MinimumFullFrameIntervalMilliseconds);
        }
    }

    private void Portal_Activity(
        object? sender,
        EventArgs e)
    {
        MarkInput();
    }

    private bool TryBeginExternalDragBridge()
    {
        if (!_pointer.TryGetCursorPosition(
                out var current))
        {
            return false;
        }

        var previous =
            _lastInactivePointer;

        var hadPrevious =
            _lastInactivePointerValid;

        var anyButtonDown =
            _pointer.IsAnyButtonDown();

        _lastInactivePointer =
            current;

        _lastInactivePointerValid =
            true;

        if (!anyButtonDown ||
            !hadPrevious)
        {
            return false;
        }

        var currentOnDestination =
            _destinationRect.Contains(
                current);

        var previousOnDestination =
            _destinationRect.Contains(
                previous);

        if (currentOnDestination &&
            !previousOnDestination)
        {
            var local =
                new PixelPoint(
                    current.X -
                        _destinationRect.Left,
                    current.Y -
                        _destinationRect.Top);

            SessionDiagnostics.Write(
                $"DragBridge destination-entry detected; previous={FormatPoint(previous)} current={FormatPoint(current)} local={FormatPoint(local)}.");

            if (_portal.Begin(
                    local))
            {
                SessionDiagnostics.Write(
                    "DragBridge activated from visible destination; native drag capture remains owned by the originating application.");

                BeginPortalCursorPolling();

                TracePointerState(
                    "drag-bridge-destination",
                    force: true);

                DrawFrame();
                return true;
            }

            SessionDiagnostics.Write(
                "DragBridge destination-entry Portal begin failed.");
            return false;
        }

        var currentOnSource =
            _sourceRect.Contains(
                current);

        var previousOnSource =
            _sourceRect.Contains(
                previous);

        if (currentOnSource &&
            !previousOnSource)
        {
            SessionDiagnostics.Write(
                $"DragBridge backing-source overshoot detected; previous={FormatPoint(previous)} current={FormatPoint(current)}.");

            if (_portal.BeginFromCurrentSource())
            {
                SessionDiagnostics.Write(
                    "DragBridge activated after destination overshoot; native drag continues on backing source.");

                BeginPortalCursorPolling();

                TracePointerState(
                    "drag-bridge-source-overshoot",
                    force: true);

                DrawFrame();
                return true;
            }

            SessionDiagnostics.Write(
                "DragBridge source-overshoot Portal begin failed.");
        }

        return false;
    }

    private void RememberInactivePointer()
    {
        if (_pointer.TryGetCursorPosition(
                out var current))
        {
            _lastInactivePointer =
                current;

            _lastInactivePointerValid =
                true;
        }
    }

    private void BeginPortalCursorPolling()
    {
        _lastInactivePointerValid =
            false;

        var interval =
            _usingD3D11
                ? 4
                : CursorPollIntervalMilliseconds;

        if (_cursorTimer.Interval !=
            interval)
        {
            _cursorTimer.Interval =
                interval;
        }

        if (_usingD3D11)
        {
            _d3dLoop?.SetContinuous(
                true);
        }

        if (!_cursorTimer.Enabled)
        {
            _cursorTimer.Start();
        }
    }

    private bool TryAttachD3D11Renderer()
    {
        if (string.Equals(
                Environment.GetEnvironmentVariable(
                    "VQM_RENDER_BACKEND"),
                "gdi",
                StringComparison.OrdinalIgnoreCase))
        {
            SessionDiagnostics.Write(
                "VQM_RENDER_BACKEND=gdi requested; skipping the D3D11 prototype.");
            return false;
        }

        D3D11PresentationLoop? loop =
            null;

        try
        {
            loop =
                new D3D11PresentationLoop(
                    _source.SourceName,
                    _source.X,
                    _source.Y,
                    _source.Width,
                    _source.Height,
                    Handle,
                    ClientSize.Width,
                    ClientSize.Height);

            if (!loop.Start(
                    TimeSpan.FromSeconds(3),
                    out var startupError))
            {
                throw startupError ??
                    new InvalidOperationException(
                        "The D3D11 presentation loop could not start.");
            }

            _d3dLoop =
                loop;

            _usingD3D11 =
                true;

            _d3dLoop.RequestFrame();

            SessionDiagnostics.Write(
                "D3D11 Desktop Duplication presentation thread initialized; DXGI pointer metadata is used and MaximumFrameLatency=1.");

            return true;
        }
        catch (Exception exception)
        {
            loop?.Dispose();

            SessionDiagnostics.Write(
                $"D3D11 renderer unavailable; retaining GDI fallback: {exception}");

            return false;
        }
    }

    private bool EnsureD3D11Healthy()
    {
        if (!_usingD3D11)
        {
            return false;
        }

        var loop =
            _d3dLoop;

        if (loop is not null &&
            !loop.IsFaulted)
        {
            return true;
        }

        var error =
            loop?.LastError;

        SessionDiagnostics.Write(
            $"D3D11 presentation thread failed; switching to GDI fallback: {error}");

        try
        {
            SwitchToGdiFallback();
        }
        catch (Exception fallbackException)
        {
            SessionDiagnostics.Write(
                $"GDI fallback activation failed: {fallbackException}");

            RegisterRenderFailure();
        }

        return false;
    }

    private void SwitchToGdiFallback()
    {
        try
        {
            _d3dLoop?.Dispose();
        }
        catch (Exception exception)
        {
            SessionDiagnostics.Write(
                $"D3D11 cleanup during fallback reported: {exception.Message}");
        }

        _d3dLoop =
            null;

        _usingD3D11 =
            false;

        _cursorTimer.Interval =
            CursorPollIntervalMilliseconds;

        if (!_gdiRenderer.IsDestinationAttached)
        {
            _gdiRenderer.AttachDestination(
                Handle);
        }

        SessionDiagnostics.Write(
            "GDI presentation fallback is active.");
    }

    private void MaybeLogD3D11Stats()
    {
        var loop =
            _d3dLoop;

        if (loop is null)
        {
            return;
        }

        var now =
            DateTimeOffset.UtcNow;

        if (now - _lastD3DStats <
            TimeSpan.FromSeconds(10))
        {
            return;
        }

        _lastD3DStats =
            now;

        var stats =
            loop.Stats;

        using var process =
            Process.GetCurrentProcess();

        var gdiObjects =
            NativeMethods.GetGuiResources(
                process.Handle,
                0);

        SessionDiagnostics.Write(
            $"D3D11 stats: recovering={loop.IsRecovering}; presents={stats.PresentedFrames}; desktopFrames={stats.DesktopFrames}; acquireTimeouts={stats.AcquireTimeouts}; pointerShapes={stats.PointerShapeUpdates}; pointerVisible={stats.PointerVisible}; frameUpdated={stats.LastDesktopFrameUpdated}; frameMs={stats.FrameCostMilliseconds:F2}; smoothMs={stats.SmoothedFrameCostMilliseconds:F2}; privateMB={process.PrivateMemorySize64 / 1048576.0:F1}; workingMB={process.WorkingSet64 / 1048576.0:F1}; handles={process.HandleCount}; gdiObjects={gdiObjects}.");
    }

    private void ApplyDwmIsolation()
    {
        try
        {
            var enabled = 1;

            NativeMethods.DwmSetWindowAttribute(
                Handle,
                DwmwaDisallowPeek,
                ref enabled,
                sizeof(int));

            NativeMethods.DwmSetWindowAttribute(
                Handle,
                DwmwaExcludedFromPeek,
                ref enabled,
                sizeof(int));
        }
        catch
        {
            // Peek isolation is non-fatal.
        }
    }

    private void Cleanup()
    {
        if (_cleanupStarted)
        {
            return;
        }

        _cleanupStarted = true;

        _frameTimer.Stop();
        _cursorTimer.Stop();

        NativeMethods.UnregisterHotKey(
            Handle,
            HotKeyExit);

        NativeMethods.UnregisterHotKey(
            Handle,
            HotKeyMode);

        NativeMethods.UnregisterHotKey(Handle, HotKeyCaptureYield);
        _captureShortcutObserver?.Dispose();
        _captureShortcutObserver = null;

        _portal.Activity -=
            Portal_Activity;

        CheckInputDesktop(force: true);
        if (_desktopSuspended) _portal.SuspendWithoutWarp();
        _portal.Dispose();

        try
        {
            _d3dLoop?.Dispose();
        }
        catch
        {
            // Renderer cleanup must not block session shutdown.
        }

        _d3dLoop =
            null;

        _gdiRenderer.Dispose();

        if (_timerResolutionRaised)
        {
            NativeMethods.timeEndPeriod(1);
            _timerResolutionRaised = false;
        }

        _cursorTimer.Dispose();
        _frameTimer.Dispose();
    }

    private static bool TryMapMouseButton(
        MouseButtons buttons,
        out NativeMouseButton button)
    {
        button = buttons switch
        {
            MouseButtons.Left =>
                NativeMouseButton.Left,

            MouseButtons.Right =>
                NativeMouseButton.Right,

            MouseButtons.Middle =>
                NativeMouseButton.Middle,

            MouseButtons.XButton1 =>
                NativeMouseButton.XButton1,

            MouseButtons.XButton2 =>
                NativeMouseButton.XButton2,

            _ =>
                NativeMouseButton.Left
        };

        return buttons is
            MouseButtons.Left or
            MouseButtons.Right or
            MouseButtons.Middle or
            MouseButtons.XButton1 or
            MouseButtons.XButton2;
    }

    private static class NativeMethods
    {
        [DllImport("kernel32.dll")]
        internal static extern uint GetCurrentThreadId();

        [DllImport("user32.dll", SetLastError = true)]
        internal static extern IntPtr GetThreadDesktop(uint threadId);

        [DllImport("user32.dll", SetLastError = true, ExactSpelling = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool GetUserObjectInformationW(
            IntPtr handle, int index, out int information, int length, out uint needed);

        [DllImport(
            "user32.dll",
            SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool RegisterHotKey(
            IntPtr window,
            int id,
            uint modifiers,
            uint virtualKey);

        [DllImport(
            "user32.dll",
            SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool UnregisterHotKey(
            IntPtr window,
            int id);

        [DllImport(
            "dwmapi.dll")]
        internal static extern int DwmSetWindowAttribute(
            IntPtr window,
            int attribute,
            ref int attributeValue,
            int attributeSize);

        [DllImport(
            "winmm.dll")]
        internal static extern uint timeBeginPeriod(
            uint period);

        [DllImport(
            "winmm.dll")]
        internal static extern uint timeEndPeriod(
            uint period);

        [DllImport(
            "user32.dll")]
        internal static extern uint GetGuiResources(
            IntPtr process,
            uint flags);
    }
}
