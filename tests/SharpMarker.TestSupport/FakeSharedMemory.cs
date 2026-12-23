using System.Buffers.Binary;
using System.Net.Sockets;
using Microsoft.Win32.SafeHandles;
using SharpMarker.Domain;

namespace SharpMarker.TestSupport;

/// <summary>
/// The shared memory of the client - the descriptors it sent, its pools and buffers as the requests described them, and, when a test asks
/// for it, the bytes of the last buffer committed to each surface.
/// </summary>
/// <remarks>Only the serving thread uses the descriptors, pools and buffers. A test thread reads the committed images, so a lock guards them.</remarks>
internal sealed class FakeSharedMemory( FakeWaylandCompositor server ) : IDisposable
{
    /// <summary><c>wl_shm.format.argb8888</c> - blue, green, red and alpha in memory, with the colours multiplied by alpha.</summary>
    private const uint Argb8888 = 0;

    private const int PixelBytes = 4;

    private readonly Queue<SafeFileHandle> _received = new( );

    private readonly Dictionary<uint, Pool> _pools = [];

    private readonly Dictionary<uint, ShmLayout> _buffers = [];

    /// <summary>The committed image of each mapped surface, or null for one that was committed while <see cref="ReadsPixels"/> was off.</summary>
    private readonly Dictionary<uint, CommittedImage?> _images = [];

    private readonly Lock _imagesLock = new( );

    /// <summary>
    /// Whether the next commits copy their buffer for <see cref="PixelAt"/>. Off by default, since most tests commit many frames and read none.
    /// </summary>
    internal bool ReadsPixels { get => Volatile.Read( ref field ); set => Volatile.Write( ref field, value ); }

    /// <summary>
    /// The pixel at (<paramref name="x"/>, <paramref name="y"/>), in buffer pixels, of the last buffer committed to the overlay surface, or null
    /// when nothing is mapped. The colours are as committed, multiplied by alpha.
    /// </summary>
    internal Rgba? PixelAt( int x, int y, string? outputName = null )
    {
        var surface = server.RequireOverlaySurface( outputName );
        lock ( _imagesLock )
        {
            if ( !_images.TryGetValue( surface, out var image ) )
            {
                return null;
            }

            if ( image is null )
            {
                throw new InvalidOperationException( $"Set {nameof( ReadsPixels )} before the commit whose pixels the test reads." );
            }

            return image.PixelAt( x, y );
        }
    }

    /// <summary>Reads from the client, and keeps the descriptors that arrive with the bytes for the requests that own them.</summary>
    internal int Receive( Socket client, Span<byte> bytes ) => DescriptorReceiver.Receive( client, bytes, _received );

    internal bool Handle( uint sender, string request, ReadOnlySpan<byte> args )
    {
        switch ( request )
        {
            case "wl_shm/0": // create_pool
                server.Record( "wl_shm.create_pool" );
                _pools[server.Create( args, "wl_shm_pool" )] = new( TakeDescriptor( ) );

                return true;
            case "wl_shm_pool/0": // create_buffer
                CreateBuffer( _pools[sender], args );

                return true;
            case "wl_shm_pool/1": // destroy
                _pools.Remove( sender, out var pool );
                pool!.Release( );
                server.Destroy( sender );

                return true;
            case "wl_shm_pool/2": // resize; the descriptor knows its own length
                return true;
            case "wl_buffer/0": // destroy
                _buffers.Remove( sender, out var buffer );
                buffer!.Pool.Release( );
                server.Destroy( sender );

                return true;
            case "wl_surface/0": // destroy; another surface may take the id
                Unmap( sender );

                return false;
            default:
                return false;
        }
    }

    /// <summary>Copies the committed buffer when the test asked for it. The client may write into the buffer again once it is released.</summary>
    internal void Commit( uint surface, uint buffer )
    {
        var image = ReadsPixels ? _buffers[buffer].Read( ) : null;
        lock ( _imagesLock )
        {
            _images[surface] = image;
        }
    }

    internal void Unmap( uint surface )
    {
        lock ( _imagesLock )
        {
            _images.Remove( surface );
        }
    }

    /// <summary>Closes every descriptor that is still open; the serving thread must have ended.</summary>
    public void Dispose( )
    {
        foreach ( var descriptor in _received )
        {
            descriptor.Dispose( );
        }

        foreach ( var pool in _pools.Values.Concat( _buffers.Values.Select( buffer => buffer.Pool ) ) )
        {
            pool.Descriptor.Dispose( );
        }
    }

    /// <summary>
    /// The descriptor of the request being handled. <c>create_pool</c> is the only request with one, and the kernel delivers descriptors in
    /// request order, never later than the bytes of their request.
    /// </summary>
    private SafeFileHandle TakeDescriptor( )
    {
        if ( !_received.TryDequeue( out var descriptor ) )
        {
            throw new InvalidOperationException( "wl_shm.create_pool arrived without a descriptor." );
        }

        return descriptor;
    }

    private void CreateBuffer( Pool pool, ReadOnlySpan<byte> args )
    {
        var offset = BinaryPrimitives.ReadInt32LittleEndian( args[4..] );
        var width = BinaryPrimitives.ReadInt32LittleEndian( args[8..] );
        var height = BinaryPrimitives.ReadInt32LittleEndian( args[12..] );
        var stride = BinaryPrimitives.ReadInt32LittleEndian( args[16..] );
        var format = BinaryPrimitives.ReadUInt32LittleEndian( args[20..] );

        pool.Retain( );
        _buffers[server.Create( args, "wl_buffer" )] = new( pool, offset, width, height, stride, format );
    }

    /// <summary>A pool's descriptor, open until the pool and all its buffers are destroyed.</summary>
    private sealed class Pool( SafeFileHandle descriptor )
    {
        private int _users = 1;

        internal SafeFileHandle Descriptor { get; } = descriptor;

        internal void Retain( ) => _users++;

        internal void Release( )
        {
            _users--;
            if ( _users == 0 )
            {
                Descriptor.Dispose( );
            }
        }
    }

    /// <summary>A buffer as its <c>create_buffer</c> request described it.</summary>
    private sealed record ShmLayout( Pool Pool, int Offset, int Width, int Height, int Stride, uint Format )
    {
        internal CommittedImage Read( )
        {
            if ( Format != Argb8888 )
            {
                throw new InvalidOperationException( $"The fake reads only Argb8888 buffers, not format 0x{Format:x}." );
            }

            var bytes = new byte[checked(Stride * Height)];
            var available = RandomAccess.GetLength( Pool.Descriptor );
            if ( ( long ) Offset + bytes.Length > available )
            {
                throw new InvalidOperationException( $"A buffer of {bytes.Length} bytes at offset {Offset} reaches past the {available} bytes of its pool." );
            }

            ReadFully( bytes );

            return new( Width, Height, Stride, bytes );
        }

        private void ReadFully( Span<byte> bytes )
        {
            var done = 0;
            while ( done < bytes.Length )
            {
                var read = RandomAccess.Read( Pool.Descriptor, bytes[done..], Offset + done );
                if ( read == 0 )
                {
                    throw new EndOfStreamException( "The client's shared memory became shorter during a read." );
                }

                done += read;
            }
        }
    }

    private sealed record CommittedImage( int Width, int Height, int Stride, byte[] Bytes )
    {
        internal Rgba PixelAt( int x, int y )
        {
            ArgumentOutOfRangeException.ThrowIfNegative( x );
            ArgumentOutOfRangeException.ThrowIfNegative( y );
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual( x, Width );
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual( y, Height );

            var pixel = Bytes.AsSpan( y * Stride + x * PixelBytes, PixelBytes );

            return new( pixel[2], pixel[1], pixel[0], pixel[3] );
        }
    }
}
