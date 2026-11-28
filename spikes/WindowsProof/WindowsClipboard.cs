using System.Runtime.ExceptionServices;
using System.Runtime.Versioning;
using SharpMarker.DesktopPreview;
using SharpMarker.Interaction.Operations;
using SharpMarker.Services.Clipboard;

namespace SharpMarker.WindowsProof;

internal interface IWindowsClipboard : IDisposable
{
    void WaitForWork( AutoResetEvent ready );

    string? ReadText( ClipboardTransfer transfer );

    void WriteText( string text, ClipboardTransfer transfer );

    byte[]? ReadShapes( ClipboardTransfer transfer );

    byte[]? ReadPng( ClipboardTransfer transfer );

    void WriteShapes( byte[] bytes, ClipboardTransfer transfer );
}

/// <summary>One clipboard STA and one outstanding transfer, even when another clipboard owner stalls a native call.</summary>
internal sealed class WindowsClipboard : IPreviewClipboard, IPreviewShapeClipboard, IDisposable
{
    private readonly object _gate = new( );

    private readonly AutoResetEvent _ready = new( false );

    private readonly TimeSpan _timeout;

    private readonly TimeProvider _time;

    private Work? _pending;

    private bool _disposed;

    private Exception? _failure;

    internal WindowsClipboard( Func<IWindowsClipboard> open, TimeSpan timeout, TimeProvider? time = null )
    {
        _timeout = timeout;
        _time = time ?? TimeProvider.System;
        var worker = new Thread( ( ) => Run( open ) ) { IsBackground = true, Name = "Windows clipboard" };
        if ( OperatingSystem.IsWindows( ) )
        {
            worker.SetApartmentState( ApartmentState.STA );
        }

        worker.Start( );
    }

    [SupportedOSPlatform( "windows" )]
    internal static WindowsClipboard Start( ) => new( ( ) => new NativeWindowsClipboard( ), TimeSpan.FromSeconds( 2 ) );

    public Task<string?> ReadAsync( CancellationToken stop = default ) =>
        Submit( static ( clipboard, transfer ) => clipboard.ReadText( transfer ), stop );

    public Task WriteAsync( string text, CancellationToken stop = default ) =>
        Submit( ( clipboard, transfer ) =>
        {
            clipboard.WriteText( text, transfer );

            return true;
        }, stop );

    public Task<PreviewClipboardData?> ReadAsync( IReadOnlyList<string> types, CancellationToken stop )
    {
        stop.ThrowIfCancellationRequested( );
        var shapes = types.Contains( ShapeClipboardCodec.Mime );
        var png = types.Contains( PreviewClipboardTypes.Png );
        if ( !shapes && !png )
        {
            return Task.FromResult<PreviewClipboardData?>( null );
        }

        return Submit<PreviewClipboardData?>( ( clipboard, transfer ) =>
        {
            if ( shapes && clipboard.ReadShapes( transfer ) is { } editable )
            {
                return new( ShapeClipboardCodec.Mime, editable );
            }

            transfer.Check( );

            return png && clipboard.ReadPng( transfer ) is { } image ? new( PreviewClipboardTypes.Png, image ) : null;
        }, stop );
    }

    public Task<bool> WriteAsync( PreviewClipboardData data, CancellationToken stop )
    {
        stop.ThrowIfCancellationRequested( );

        return data.Type == ShapeClipboardCodec.Mime
            ? Submit( ( clipboard, transfer ) =>
            {
                clipboard.WriteShapes( data.Bytes, transfer );

                return true;
            }, stop )
            : Task.FromResult( false );
    }

    public Task<string?> FingerprintAsync( CancellationToken stop )
    {
        stop.ThrowIfCancellationRequested( );

        // Conditional file copy requires an additional format and an atomic comparison under clipboard ownership.
        return Task.FromResult<string?>( null );
    }

    private async Task<T> Submit<T>( Func<IWindowsClipboard, ClipboardTransfer, T> run, CancellationToken stop )
    {
        stop.ThrowIfCancellationRequested( );
        var transfer = new ClipboardTransfer( _time, _timeout, stop );
        var work = new Work<T>( run, transfer );
        lock ( _gate )
        {
            if ( _failure is { } failure )
            {
                ExceptionDispatchInfo.Throw( failure );
            }

            ObjectDisposedException.ThrowIf( _disposed, this );
            if ( _pending is not null )
            {
                throw new PreviewClipboardException( WorkerNoticeId.SystemClipboardBusy );
            }

            _pending = work;
            _ready.Set( );
        }

        (T Value, Exception? Error) result;
        try
        {
            result = await work.Result.WaitAsync( _timeout, _time, stop )
                .ConfigureAwait( false );
        }
        catch ( TimeoutException )
        {
            throw transfer.Abandon( new PreviewClipboardException( WorkerNoticeId.OperationTimeout ) );
        }
        catch ( OperationCanceledException error )
        {
            throw transfer.Abandon( error );
        }

        if ( result.Error is { } fault )
        {
            ExceptionDispatchInfo.Throw( fault );
        }

        return result.Value;
    }

    private void Run( Func<IWindowsClipboard> open )
    {
        try
        {
            using var clipboard = open( );
            while ( true )
            {
                clipboard.WaitForWork( _ready );
                Work? work;
                lock ( _gate )
                {
                    if ( _disposed )
                    {
                        return;
                    }

                    work = _pending;
                }

                work?.Execute( clipboard, ( ) =>
                {
                    lock ( _gate )
                    {
                        _pending = null;
                    }
                } );
            }
        }
        catch ( Exception error ) when ( error is not OutOfMemoryException )
        {
            lock ( _gate )
            {
                _failure = error;
                _pending?.Fail( error );
                _pending = null;
            }
        }
        finally
        {
            lock ( _gate )
            {
                _disposed = true;
                _ready.Dispose( );
            }
        }
    }

    public void Dispose( )
    {
        lock ( _gate )
        {
            if ( _disposed )
            {
                return;
            }

            _disposed = true;
            _pending?.Cancel( );
            _ready.Set( );
        }
    }

    private abstract class Work
    {
        internal abstract void Execute( IWindowsClipboard clipboard, Action release );

        internal abstract void Fail( Exception error );

        internal abstract void Cancel( );
    }

    private sealed class Work<T>( Func<IWindowsClipboard, ClipboardTransfer, T> run, ClipboardTransfer transfer ) : Work
    {
        private readonly TaskCompletionSource<(T Value, Exception? Error)> _result = new( TaskCreationOptions.RunContinuationsAsynchronously );

        internal Task<(T Value, Exception? Error)> Result => _result.Task;

        internal override void Execute( IWindowsClipboard clipboard, Action release )
        {
            try
            {
                transfer.Check( );
                var value = run( clipboard, transfer );
                transfer.CheckCompletion( );
                release( );
                _result.TrySetResult( (value, null) );
            }
            catch ( Exception error ) when ( error is not OutOfMemoryException )
            {
                release( );
                Fail( error );
            }
        }

        internal override void Fail( Exception error ) => _result.TrySetResult( (default!, error) );

        internal override void Cancel( ) => Fail( transfer.Abandon( new OperationCanceledException( ) ) );
    }
}

internal sealed class ClipboardTransfer( TimeProvider time, TimeSpan timeout, CancellationToken stop )
{
    private readonly long _started = time.GetTimestamp( );

    private int _publication;

    internal void Check( )
    {
        stop.ThrowIfCancellationRequested( );
        if ( time.GetElapsedTime( _started ) >= timeout )
        {
            throw new PreviewClipboardException( WorkerNoticeId.OperationTimeout );
        }

        if ( Volatile.Read( ref _publication ) == Abandoned )
        {
            throw new OperationCanceledException( );
        }
    }

    // The transition is shared with timeout and cancellation so queued copies cannot publish after being abandoned.
    internal void BeginPublication( )
    {
        Check( );
        if ( Interlocked.CompareExchange( ref _publication, Publishing, Pending ) != Pending )
        {
            throw new OperationCanceledException( );
        }
    }

    internal void CheckCompletion( )
    {
        try
        {
            Check( );
        }
        catch ( Exception error ) when ( error is OperationCanceledException or PreviewClipboardException )
        {
            throw Abandon( error );
        }
    }

    internal Exception Abandon( Exception reason ) => Interlocked.CompareExchange( ref _publication, Abandoned, Pending ) == Publishing
        ? new PreviewClipboardException( WorkerNoticeId.ClipboardPublicationUncertain )
        : reason;

    private const int Pending = 0;

    private const int Publishing = 1;

    private const int Abandoned = 2;
}
