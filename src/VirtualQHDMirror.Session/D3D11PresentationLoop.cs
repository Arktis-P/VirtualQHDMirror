using System;
using System.Threading;

namespace VirtualQHDMirror.Session;

internal readonly record struct D3D11PresentationStats(
    long PresentedFrames,
    long DesktopFrames,
    long AcquireTimeouts,
    long PointerShapeUpdates,
    bool PointerVisible,
    bool LastDesktopFrameUpdated,
    double FrameCostMilliseconds,
    double SmoothedFrameCostMilliseconds);

internal sealed class D3D11PresentationLoop : IDisposable
{
    private readonly string _sourceDeviceName;
    private readonly int _sourceLeft;
    private readonly int _sourceTop;
    private readonly int _sourceWidth;
    private readonly int _sourceHeight;
    private readonly IntPtr _destinationWindow;
    private readonly int _destinationWidth;
    private readonly int _destinationHeight;
    private readonly AutoResetEvent _wake = new(false);
    private readonly ManualResetEventSlim _startup = new(false);
    private readonly object _stateGate = new();

    private Thread? _thread;
    private D3D11PresentationStats _stats;
    private Exception? _lastError;
    private int _stopRequested;
    private int _continuous;
    private int _faulted;
    private int _recovering;
    private int _suspended;
    private int _suppressCursor;
    private bool _disposed;

    public D3D11PresentationLoop(
        string sourceDeviceName,
        int sourceLeft,
        int sourceTop,
        int sourceWidth,
        int sourceHeight,
        IntPtr destinationWindow,
        int destinationWidth,
        int destinationHeight)
    {
        _sourceDeviceName = sourceDeviceName;
        _sourceLeft = sourceLeft;
        _sourceTop = sourceTop;
        _sourceWidth = sourceWidth;
        _sourceHeight = sourceHeight;
        _destinationWindow = destinationWindow;
        _destinationWidth = destinationWidth;
        _destinationHeight = destinationHeight;
    }

    public bool IsFaulted =>
        Volatile.Read(ref _faulted) != 0;

    public bool IsRecovering => Volatile.Read(ref _recovering) != 0;

    public void SetSuspended(bool suspended)
    {
        Interlocked.Exchange(ref _suspended, suspended ? 1 : 0);
        if (!_disposed && !IsFaulted) _wake.Set();
    }

    public void SetCursorSuppressed(bool suppressed)
    {
        Interlocked.Exchange(ref _suppressCursor, suppressed ? 1 : 0);
        RequestFrame();
    }

    public Exception? LastError
    {
        get
        {
            lock (_stateGate)
            {
                return _lastError;
            }
        }
    }

    public D3D11PresentationStats Stats
    {
        get
        {
            lock (_stateGate)
            {
                return _stats;
            }
        }
    }

    public bool Start(
        TimeSpan timeout,
        out Exception? startupError)
    {
        EnsureNotDisposed();

        if (_thread is not null)
        {
            throw new InvalidOperationException(
                "The D3D11 presentation loop has already been started.");
        }

        _thread =
            new Thread(ThreadMain)
            {
                IsBackground = true,
                Name = "VirtualQHDMirror D3D11 Presentation"
            };

        _thread.Start();

        if (!_startup.Wait(timeout))
        {
            startupError =
                new TimeoutException(
                    "The D3D11 presentation thread did not initialize in time.");

            StopThread();
            return false;
        }

        startupError = LastError;
        return !IsFaulted;
    }

    public void RequestFrame()
    {
        if (_disposed ||
            IsFaulted)
        {
            return;
        }

        _wake.Set();
    }

    public void SetContinuous(
        bool enabled)
    {
        if (_disposed ||
            IsFaulted)
        {
            return;
        }

        Interlocked.Exchange(
            ref _continuous,
            enabled ? 1 : 0);

        _wake.Set();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        StopThread();

        if (_thread is null ||
            !_thread.IsAlive)
        {
            _startup.Dispose();
            _wake.Dispose();
        }
    }

    private void ThreadMain()
    {
        D3D11MirrorRenderer? renderer = null;
        var started = false;
        var failures = 0;
        var firstFrame = true;

        try
        {
            while (Volatile.Read(ref _stopRequested) == 0)
            {
                if (Volatile.Read(ref _suspended) != 0)
                {
                    _wake.WaitOne(250);
                    continue;
                }

                if (renderer is not null && !firstFrame &&
                    Volatile.Read(ref _continuous) == 0)
                {
                    _wake.WaitOne();
                }

                if (Volatile.Read(ref _stopRequested) != 0) break;
                if (Volatile.Read(ref _suspended) != 0) continue;

                try
                {
                    if (renderer is null)
                    {
                        renderer = new D3D11MirrorRenderer(
                            _sourceDeviceName, _sourceLeft, _sourceTop,
                            _sourceWidth, _sourceHeight);
                        renderer.AttachDestination(
                            _destinationWindow, _destinationWidth, _destinationHeight);

                        if (!started)
                        {
                            started = true;
                            _startup.Set();
                        }

                        firstFrame = true;
                    }

                    var result = renderer.RenderFrame(_destinationWidth, _destinationHeight,
                        Volatile.Read(ref _suppressCursor) != 0);
                    if (!result.Success)
                    {
                        // A new duplication may time out before its first image.
                        // No present and no fault; retry even in adaptive/idle mode.
                        WaitForRetry(100);
                        continue;
                    }

                    firstFrame = false;
                    if (failures > 0)
                    {
                        SessionDiagnostics.Write(
                            $"CaptureRecovery D3D11 restored after {failures} attempt(s).");
                        failures = 0;
                    }

                    lock (_stateGate)
                    {
                        _lastError = null;
                        _stats = new D3D11PresentationStats(
                            renderer.PresentedFrames, renderer.DesktopFrames,
                            renderer.AcquireTimeouts, renderer.PointerShapeUpdates,
                            renderer.PointerVisible, result.DesktopFrameUpdated,
                            result.FrameCostMilliseconds, result.SmoothedFrameCostMilliseconds);
                    }
                    Interlocked.Exchange(ref _recovering, 0);
                }
                catch (Exception exception) when (started)
                {
                    // A live session gets a fresh device/output/duplication/swap chain
                    // on its owning thread, never a second concurrent presenter.
                    failures++;
                    lock (_stateGate) _lastError = exception;
                    Interlocked.Exchange(ref _recovering, 1);
                    DisposeRenderer(ref renderer);

                    var transient = IsDesktopTransitionError(exception);
                    if (!transient && failures >= 6)
                    {
                        throw;
                    }

                    var delay = Math.Min(5000, 250 << Math.Min(failures - 1, 5));
                    SessionDiagnostics.Write(
                        $"CaptureRecovery D3D11 retry={failures}; delayMs={delay}; " +
                        $"hr=0x{exception.HResult:X8}; transient={transient}; source={_sourceDeviceName}; " +
                        $"error={exception.Message}");
                    WaitForRetry(delay);
                }
            }
        }
        catch (Exception exception)
        {
            lock (_stateGate) _lastError = exception;
            Interlocked.Exchange(ref _faulted, 1);
        }
        finally
        {
            DisposeRenderer(ref renderer);
            Interlocked.Exchange(ref _recovering, 0);
            _startup.Set();
        }
    }

    private static bool IsDesktopTransitionError(Exception exception)
    {
        // HRESULT values from winerror.h; avoid depending on binding enum names.
        return unchecked((uint)exception.HResult) is
            0x887A0026u or // DXGI_ERROR_ACCESS_LOST
            0x80070005u or // E_ACCESSDENIED (secure desktop)
            0x887A002Bu or // DXGI_ERROR_ACCESS_DENIED
            0x887A0028u or // DXGI_ERROR_SESSION_DISCONNECTED
            0x887A0022u;   // DXGI_ERROR_NOT_CURRENTLY_AVAILABLE
    }

    private void WaitForRetry(int milliseconds)
    {
        // Frame requests cannot shorten the recovery backoff; Stop remains responsive.
        var until = Environment.TickCount64 + milliseconds;
        while (Volatile.Read(ref _stopRequested) == 0)
        {
            var remaining = until - Environment.TickCount64;
            if (remaining <= 0) return;
            Thread.Sleep((int)Math.Min(remaining, 50));
        }
    }

    private static void DisposeRenderer(ref D3D11MirrorRenderer? renderer)
    {
        var old = renderer;
        renderer = null;
        try
        {
            old?.Dispose();
        }
        catch (Exception exception)
        {
            SessionDiagnostics.Write($"CaptureRecovery renderer cleanup: {exception.Message}");
        }
    }

    private void StopThread()
    {
        Interlocked.Exchange(
            ref _stopRequested,
            1);

        _wake.Set();

        var thread =
            _thread;

        if (thread is null ||
            thread ==
            Thread.CurrentThread)
        {
            return;
        }

        thread.Join(
            millisecondsTimeout: 2000);
    }

    private void EnsureNotDisposed()
    {
        if (_disposed)
        {
            throw new ObjectDisposedException(
                nameof(D3D11PresentationLoop));
        }
    }
}
