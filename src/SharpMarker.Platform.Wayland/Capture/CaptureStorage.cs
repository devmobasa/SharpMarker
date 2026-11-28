using global::Wayland;
using Microsoft.Win32.SafeHandles;

namespace SharpMarker.Platform.Wayland;

/// <summary>
/// Shared memory one capture writes into, at the size, stride and format the protocol negotiated. Unlike a display buffer it is not
/// retired by <c>wl_buffer.release</c>: a capture completes with its frame's ready event. The owner allocates and retires storage; a frame
/// handed to a worker leases it and returns it after copying. Storage whose capture failed, timed out or was canceled is retired, never
/// reused, so a late write by the compositor can never reach pixels anyone reads.
/// </summary>
internal sealed class CaptureStorage
{
    /// <summary>The largest output a capture accepts, as for display buffers.</summary>
    internal const long MaximumPixels = 64L * 1024 * 1024;

    private readonly Lock _gate = new( );

    private readonly SafeFileHandle _fd;

    private readonly nint _data;

    private readonly int _length;

    private bool _leased;

    private bool _retired;

    private bool _unmapped;

    internal CaptureStorage( WlShm shm, int width, int height, int stride, WlShm.FormatEnum format )
    {
        if ( !Valid( width, height, stride ) )
        {
            throw new ArgumentOutOfRangeException( nameof( width ), $"A {width}x{height} capture with stride {stride} is not accepted." );
        }

        Width = width;
        Height = height;
        Stride = stride;
        Format = format;
        _length = stride * height;
        _fd = new( PosixInterop.CreateMemFd( LocalNames.WayscriberCapture, _length ), ownsHandle: true );
        try
        {
            _data = PosixInterop.Map( checked(( int ) _fd.DangerousGetHandle( )), _length );
            Pool = shm.CreatePool( checked(( int ) _fd.DangerousGetHandle( )), _length );
            Buffer = Pool.CreateBuffer( 0, width, height, stride, format );
        }
        catch
        {
            Retire( );

            throw;
        }
    }

    internal int Width { get; }

    internal int Height { get; }

    internal int Stride { get; }

    internal WlShm.FormatEnum Format { get; }

    internal WlShmPool? Pool { get; private set; }

    internal WlBuffer? Buffer { get; private set; }

    /// <summary>Neither leased nor retired: the owner may attach it to the next capture.</summary>
    internal bool Free
    {
        get
        {
            lock ( _gate )
            {
                return !_leased && !_retired;
            }
        }
    }

    /// <summary>
    /// A positive size within <see cref="MaximumPixels"/>, a stride that holds a row of four-byte pixels, and a total that fits one
    /// mapping. Checked separately from the pixel limit, so a hostile stride cannot overflow the allocation.
    /// </summary>
    internal static bool Valid( int width, int height, int stride ) => width > 0 &&
                                                                       height > 0 &&
                                                                       ( long ) width * height <= MaximumPixels &&
                                                                       stride >= ( long ) width * 4 &&
                                                                       ( long ) stride * height <= int.MaxValue;

    internal bool Matches( int width, int height, int stride, WlShm.FormatEnum format ) =>
        Width == width && Height == height && Stride == stride && Format == format;

    /// <summary>The captured bytes, rows <see cref="Stride"/> apart; read only after the frame is ready and while it is leased.</summary>
    internal unsafe ReadOnlySpan<byte> Bytes => new( ( void* ) _data, _length );

    internal void Lease( )
    {
        lock ( _gate )
        {
            _leased = true;
        }
    }

    /// <summary>A worker is done with the pixels; from any thread. Storage retired meanwhile is unmapped now.</summary>
    internal void Return( )
    {
        lock ( _gate )
        {
            _leased = false;
            if ( _retired )
            {
                Unmap( );
            }
        }
    }

    /// <summary>
    /// On the owner thread: destroys the buffer and pool, then unmaps unless a worker still reads it, in which case its return unmaps it.
    /// The compositor keeps its own mapping of anything it still writes.
    /// </summary>
    internal void Retire( )
    {
        if ( _retired )
        {
            return;
        }

        Buffer?.Destroy( );
        Pool?.Destroy( );
        Buffer = null;
        Pool = null;
        lock ( _gate )
        {
            _retired = true;
            if ( !_leased )
            {
                Unmap( );
            }
        }
    }

    private void Unmap( )
    {
        if ( _unmapped )
        {
            return;
        }

        _unmapped = true;
        try
        {
            if ( _data != 0 )
            {
                PosixInterop.Unmap( _data, _length );
            }
        }
        finally
        {
            _fd.Dispose( );
        }
    }
}

file static class LocalNames
{
    internal const string WayscriberCapture = "wayscriber-capture";
}
