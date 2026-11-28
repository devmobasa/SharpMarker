using global::Wayland;
using Microsoft.Extensions.Logging;
using Microsoft.Win32.SafeHandles;
using SkiaSharp;

namespace SharpMarker.Platform.Wayland;

/// <summary>The bitmap borrows mapped bytes; only a released buffer (or a disconnected display) may retire those bytes.</summary>
internal sealed class ShmBuffer : IDisposable
{
    private readonly SafeFileHandle _fd;

    private readonly nint _data;

    private readonly int _length;

    private readonly bool _locked;

    private bool _disposed;

    private bool _protocolReleased;

    internal ShmBuffer( WlShm shm, int width, int height, bool lockPages, ILogger logger )
    {
        if ( width <= 0 || height <= 0 || ( long ) width * height > 64 * 1024 * 1024 )
        {
            throw new ArgumentOutOfRangeException( nameof( width ), "Buffers must fit the 64 MP limit." );
        }

        var stride = checked(width * 4);
        _length = checked(stride * height);
        _fd = new( PosixInterop.CreateMemFd( ProtocolNames.AppId, _length ), ownsHandle: true );
        try
        {
            _data = PosixInterop.Map( checked(( int ) _fd.DangerousGetHandle( )), _length );
            Pool = shm.CreatePool( checked(( int ) _fd.DangerousGetHandle( )), _length );
            Buffer = Pool.CreateBuffer( 0, width, height, stride, WlShm.FormatEnum.Argb8888 );
            Bitmap = new( );
            if ( !Bitmap.InstallPixels( new( width, height, SKColorType.Bgra8888, SKAlphaType.Premul ), _data, stride ) )
            {
                throw new InvalidOperationException( "Skia could not borrow shared memory." );
            }

            using ( var canvas = new SKCanvas( Bitmap ) )
            {
                canvas.Clear( SKColors.Transparent );
            }

            if ( lockPages )
            {
                _locked = PosixInterop.TryLock( _data, _length, out var error );
                if ( !_locked )
                {
                    logger.LogWarning( "Shared memory page locking failed (errno {Error}); continuing without locked pages.", error );
                }
            }
        }
        catch
        {
            Dispose( );

            throw;
        }
    }

    internal WlShmPool Pool { get; } = null!;

    internal WlBuffer Buffer { get; } = null!;

    internal SKBitmap Bitmap { get; } = null!;

    internal void ReleaseProtocol( )
    {
        if ( _protocolReleased )
        {
            return;
        }

        _protocolReleased = true;
        Buffer?.Destroy( );
        Pool?.Destroy( );
    }

    public void Dispose( )
    {
        if ( _disposed )
        {
            return;
        }

        _disposed = true;
        Bitmap?.Dispose( );
        ReleaseProtocol( );
        try
        {
            if ( _locked )
            {
                PosixInterop.Unlock( _data, _length );
            }
        }
        finally
        {
            try
            {
                PosixInterop.Unmap( _data, _length );
            }
            finally
            {
                _fd.Dispose( );
            }
        }
    }
}
