using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using SharpMarker.DesktopPreview;
using SharpMarker.Interaction.Operations;
using Windows.Graphics.Capture;
using Windows.Graphics.DirectX;
using WinRT;

namespace SharpMarker.WindowsProof;

[SupportedOSPlatform( "windows10.0.19041" )]
internal sealed class WindowsDisplayCapture : IPreviewDisplayCapture, IWindowsDisplayFrameSource
{
    private int _busy;

    public bool IsAvailable { get; } = Probe( );

    public async Task<PreviewDisplayCaptureResult> CaptureAsync( PreviewDisplayCaptureTarget target, CancellationToken stop )
    {
        stop.ThrowIfCancellationRequested( );
        PreviewDisplayCaptureFrame? snapshot = null;
        var capture = StartFrames( target, TimeSpan.Zero, frame =>
        {
            snapshot = frame;

            return false;
        }, stop, Budget );

        try
        {
            var result = await capture.WaitAsync( Budget, stop ).ConfigureAwait( false );

            return result.Failure is { } failed ? new( null, failed ) : new( snapshot );
        }
        catch ( TimeoutException )
        {
            return new( null, WorkerNoticeId.OperationTimeout );
        }
        catch ( OperationCanceledException ) when ( !stop.IsCancellationRequested )
        {
            return new( null, WorkerNoticeId.OperationTimeout );
        }
    }

    public Task<WindowsDisplayFramesResult> ReadFramesAsync( PreviewDisplayCaptureTarget target, TimeSpan interval,
        Func<PreviewDisplayCaptureFrame, bool> accept, CancellationToken stop ) => StartFrames( target, interval, accept, stop );

    private Task<WindowsDisplayFramesResult> StartFrames( PreviewDisplayCaptureTarget target, TimeSpan interval,
        Func<PreviewDisplayCaptureFrame, bool> accept, CancellationToken stop, TimeSpan? timeout = null )
    {
        stop.ThrowIfCancellationRequested( );
        ArgumentOutOfRangeException.ThrowIfLessThan( interval, TimeSpan.Zero );
        if ( !IsAvailable )
        {
            return Task.FromResult( Failed( WorkerNoticeId.DirectCaptureUnavailable ) );
        }

        if ( Interlocked.CompareExchange( ref _busy, 1, 0 ) != 0 )
        {
            return Task.FromResult( Failed( WorkerNoticeId.CaptureDisplayBusy ) );
        }

        var deadline = CancellationTokenSource.CreateLinkedTokenSource( stop );
        if ( timeout is { } budget )
        {
            deadline.CancelAfter( budget );
        }

        var capture = Task.Run( ( ) =>
        {
            try
            {
                return Capture( target, interval, accept, deadline.Token );
            }
            finally
            {
                deadline.Dispose( );
                Volatile.Write( ref _busy, 0 );
            }
        } );

        // A capture whose waiter gives up, at a budget or a cancel, still ends on its own by its cancellation; that fault is observed
        // here, or the unobserved-task handler would end the preview over it. A waiter that stays still sees it.
        _ = capture.ContinueWith( static ended => _ = ended.Exception, CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default );

        return capture;
    }

    private static WindowsDisplayFramesResult Capture( PreviewDisplayCaptureTarget target, TimeSpan interval,
        Func<PreviewDisplayCaptureFrame, bool> accept, CancellationToken stop )
    {
        long delivered = 0;
        long skipped = 0;
        try
        {
            stop.ThrowIfCancellationRequested( );
            var initialized = NativeMethods.RoInitialize( MultiThreaded );
            Marshal.ThrowExceptionForHR( initialized );
            try
            {
                return CaptureInitialized( target, interval, accept, stop, ref delivered, ref skipped );
            }
            finally
            {
                NativeMethods.RoUninitialize( );
            }
        }
        catch ( Exception error ) when ( error is ExternalException or InvalidOperationException or UnauthorizedAccessException )
        {
            Console.Error.WriteLine( $"Windows display capture failed with 0x{error.HResult:X8}." );

            return Failed( FailureOf( error.HResult ), delivered, skipped );
        }
    }

    private static WindowsDisplayFramesResult CaptureInitialized( PreviewDisplayCaptureTarget target, TimeSpan interval,
        Func<PreviewDisplayCaptureFrame, bool> accept, CancellationToken stop, ref long delivered, ref long skipped )
    {
        var display = target.Display;
        if ( !MonitorMatches( display ) )
        {
            return Failed( WorkerNoticeId.CaptureDisplayChanged );
        }

        var item = CreateItem( display.Id );
        var size = item.Size;
        if ( size.Width != display.Bounds.Width || size.Height != display.Bounds.Height || !MonitorMatches( display ) )
        {
            return Failed( WorkerNoticeId.CaptureDisplayChanged );
        }

        if ( !WindowsCapturePixels.ValidContent( size.Width, size.Height, ( uint ) size.Width, ( uint ) size.Height ) )
        {
            return Failed( WorkerNoticeId.ScreenshotIncomplete );
        }

        using var device = new WindowsCaptureDevice( );
        using var pool = Direct3D11CaptureFramePool.CreateFreeThreaded( device.Projected, DirectXPixelFormat.B8G8R8A8UIntNormalized, FrameBuffers, size );
        using var session = pool.CreateCaptureSession( item );
        session.IsCursorCaptureEnabled = false;

        using var wake = new CaptureFrameWake( stop );
        var closed = 0;
        void OnClosed( GraphicsCaptureItem sender, object args )
        {
            Volatile.Write( ref closed, 1 );
            wake.Signal( );
        }

        void OnFrameArrived( Direct3D11CaptureFramePool sender, object args ) => wake.Signal( );

        item.Closed += OnClosed;
        try
        {
            pool.FrameArrived += OnFrameArrived;
            stop.ThrowIfCancellationRequested( );
            if ( NativeMethods.DwmFlush( ) < 0 )
            {
                return Failed( WorkerNoticeId.CaptureWindowsNotExcluded );
            }

            stop.ThrowIfCancellationRequested( );
            var afterExclusion = Stopwatch.GetElapsedTime( 0, Stopwatch.GetTimestamp( ) );
            var pacer = new WindowsFramePacer( interval );
            var lastGeometryCheck = Stopwatch.GetTimestamp( );
            session.StartCapture( );
            while ( Volatile.Read( ref closed ) == 0 )
            {
                stop.ThrowIfCancellationRequested( );
                if ( Stopwatch.GetElapsedTime( lastGeometryCheck ) >= GeometryPoll )
                {
                    device.CheckDevice( );
                    if ( !MonitorMatches( display ) )
                    {
                        return Failed( WorkerNoticeId.CaptureDisplayChanged, delivered, skipped );
                    }

                    lastGeometryCheck = Stopwatch.GetTimestamp( );
                }

                using var frame = pool.TryGetNextFrame( );
                if ( frame is null )
                {
                    wake.Wait( GeometryPoll - Stopwatch.GetElapsedTime( lastGeometryCheck ) );

                    continue;
                }

                var content = frame.ContentSize;
                if ( content.Width != size.Width || content.Height != size.Height )
                {
                    return Failed( WorkerNoticeId.CaptureDisplayChanged, delivered, skipped );
                }

                var captured = frame.SystemRelativeTime;
                if ( captured < afterExclusion || !pacer.Accept( captured ) )
                {
                    skipped++;

                    continue;
                }

                using var surface = frame.Surface;
                var pixels = device.Read( surface, content.Width, content.Height, stop );
                device.CheckDevice( );
                stop.ThrowIfCancellationRequested( );
                if ( Volatile.Read( ref closed ) != 0 )
                {
                    return Failed( WorkerNoticeId.CaptureTargetClosed, delivered, skipped );
                }

                if ( !MonitorMatches( display ) )
                {
                    return Failed( WorkerNoticeId.CaptureDisplayChanged, delivered, skipped );
                }

                lastGeometryCheck = Stopwatch.GetTimestamp( );
                if ( pixels is not { } valid )
                {
                    return Failed( WorkerNoticeId.CaptureFrameUnusable, delivered, skipped );
                }

                delivered++;
                if ( !accept( new( target, captured, valid ) ) )
                {
                    return new( delivered, skipped );
                }
            }

            return Failed( WorkerNoticeId.CaptureTargetClosed, delivered, skipped );
        }
        finally
        {
            wake.Close( );
            pool.FrameArrived -= OnFrameArrived;
            item.Closed -= OnClosed;
        }
    }

    internal static unsafe GraphicsCaptureItem CreateItem( nint monitor )
    {
        using var factory = ActivationFactory.Get( "Windows.Graphics.Capture.GraphicsCaptureItem", CaptureItemInterop );
        var create = ( delegate* unmanaged[Stdcall]< nint, nint, Guid*, nint*, int > ) WindowsCaptureDevice.Slot( factory.ThisPtr, CreateForMonitor );
        var iid = CaptureItem;
        nint result;
        Marshal.ThrowExceptionForHR( create( factory.ThisPtr, monitor, &iid, &result ) );
        using var owned = new ComReference( result );

        return GraphicsCaptureItem.FromAbi( result );
    }

    private static unsafe bool MonitorMatches( PreviewDisplay display )
    {
        var info = new NativeMethods.MonitorInfoEx { Size = ( uint ) sizeof( NativeMethods.MonitorInfoEx ) };
        if ( display.Id == 0 || display.OutputName is null || !NativeMethods.GetMonitorInfo( display.Id, &info ) )
        {
            return false;
        }

        var bounds = display.Bounds;
        var monitor = info.Monitor;

        return string.Equals( new string( info.Device ), display.OutputName, StringComparison.OrdinalIgnoreCase ) &&
               (monitor.Left, monitor.Top, monitor.Right, monitor.Bottom) == (bounds.X, bounds.Y, bounds.Right, bounds.Bottom);
    }

    private static bool Probe( )
    {
        if ( !OperatingSystem.IsWindowsVersionAtLeast( 10, 0, 19041 ) )
        {
            return false;
        }

        try
        {
            var apartment = Thread.CurrentThread.GetApartmentState( ) == ApartmentState.STA ? SingleThreaded : MultiThreaded;
            Marshal.ThrowExceptionForHR( NativeMethods.RoInitialize( apartment ) );
            try
            {
                return GraphicsCaptureSession.IsSupported( );
            }
            finally
            {
                NativeMethods.RoUninitialize( );
            }
        }
        catch ( Exception error ) when ( error is ExternalException or TypeLoadException or PlatformNotSupportedException )
        {
            return false;
        }
    }

    private static WindowsDisplayFramesResult Failed( WorkerNoticeId reason, long delivered = 0, long skipped = 0 ) => new( delivered, skipped, reason );

    internal static WorkerNoticeId FailureOf( int status ) => status switch
    {
        unchecked(( int ) 0x80070005) or unchecked(( int ) 0x887A0026) => WorkerNoticeId.CaptureFrameUnusable,
        unchecked(( int ) 0x887A0005) or unchecked(( int ) 0x887A0006) or unchecked(( int ) 0x887A0007) or
            unchecked(( int ) 0x887A0020) => WorkerNoticeId.CaptureDeviceLost,
        unchecked(( int ) 0x80000013) => WorkerNoticeId.CaptureTargetClosed,
        _ => WorkerNoticeId.ScreenshotIncomplete
    };

    private static readonly Guid CaptureItemInterop = new( "3628e81b-3cac-4c60-b7f4-23ce0e0c3356" );

    private static readonly Guid CaptureItem = new( "79c3f95b-31f7-4ec2-a464-632ef5d30760" );

    private static readonly TimeSpan Budget = TimeSpan.FromSeconds( 5 );

    private static readonly TimeSpan GeometryPoll = TimeSpan.FromMilliseconds( 500 );

    private const int CreateForMonitor = 4;

    private const int FrameBuffers = 2;

    private const uint SingleThreaded = 0;

    private const uint MultiThreaded = 1;
}
