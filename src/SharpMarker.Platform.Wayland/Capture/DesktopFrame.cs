using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using global::Wayland;
using SharpMarker.Domain;

namespace SharpMarker.Platform.Wayland;

/// <summary>How a captured buffer is laid out: its size and stride as stored, its shm format, and what turns it upright.</summary>
internal readonly record struct CaptureLayout( int BufferWidth, int BufferHeight, int Stride, WlShm.FormatEnum Format, OutputTransform Transform, bool YInvert )
{
    public (int Width, int Height) Upright => CaptureOrientation.Upright( BufferWidth, BufferHeight, Transform );

    /// <summary>ABGR and XBGR keep red in the lowest bits; ARGB and XRGB keep blue there, as Skia's BGRA does.</summary>
    public bool Swaps => Format is WlShm.FormatEnum.Abgr8888 or WlShm.FormatEnum.Xbgr8888 or WlShm.FormatEnum.Abgr2101010 or WlShm.FormatEnum.Xbgr2101010;

    /// <summary>Ten bits for each colour and two for alpha, in the same four bytes.</summary>
    public bool IsTenBit => Format is WlShm.FormatEnum.Xrgb2101010 or WlShm.FormatEnum.Argb2101010 or WlShm.FormatEnum.Xbgr2101010
        or WlShm.FormatEnum.Abgr2101010;
}

/// <summary>
/// An output's pixels from a direct capture, upright, leased until disposed. Any thread may read it; disposing returns the shared memory to
/// the capture. The desktop is opaque, so alpha is always full.
/// </summary>
public sealed class DesktopFrame : IDisposable
{
    /// <summary>Full alpha in a BGRA pixel read as a little-endian word: a desktop capture is opaque.</summary>
    private const uint OpaqueAlpha = 0xFF000000;

    private readonly CaptureStorage _storage;

    private readonly CaptureLayout _layout;

    private int _disposed;

    internal DesktopFrame( CaptureStorage storage, OutputTransform transform, bool yInvert, string backend, bool verified, CaptureGeometry output )
    {
        Output = output;
        _storage = storage;
        _layout = new( storage.Width, storage.Height, storage.Stride, storage.Format, transform, yInvert );
        (Width, Height) = _layout.Upright;
        Backend = backend;
        Verified = verified;
        storage.Lease( );
    }

    /// <summary>Upright width in native pixels.</summary>
    public int Width { get; }

    /// <summary>Upright height in native pixels.</summary>
    public int Height { get; }

    /// <summary>The output as it was when read: a worker that mapped a selection onto older geometry must not use these pixels.</summary>
    public CaptureGeometry Output { get; }

    /// <summary>The protocol that captured it: <c>ext</c> or <c>wlr</c>.</summary>
    public string Backend { get; }

    /// <summary>
    /// The whole requested output, unchanged since the capture was asked for, at its native size: exact enough for a verified freeze or an
    /// annotated export.
    /// </summary>
    public bool Verified { get; }

    /// <summary>Tightly packed, upright BGRA with full alpha.</summary>
    public RasterPixels ToRaster( )
    {
        ObjectDisposedException.ThrowIf( _disposed != 0, this );

        return Upright( _storage.Bytes, _layout );
    }

    /// <summary>The pixel at an upright native position, read straight from the shared memory.</summary>
    public Rgba Sample( int x, int y )
    {
        ObjectDisposedException.ThrowIf( _disposed != 0, this );

        return Sample( _storage.Bytes, _layout, x, y );
    }

    public void Dispose( )
    {
        if ( Interlocked.Exchange( ref _disposed, 1 ) == 0 )
        {
            _storage.Return( );
        }
    }

    /// <summary>Tightly packed, upright BGRA with full alpha, from a buffer laid out as <paramref name="layout"/> says.</summary>
    internal static RasterPixels Upright( ReadOnlySpan<byte> source, CaptureLayout layout )
    {
        var (width, height) = layout.Upright;
        var pixels = GC.AllocateUninitializedArray<byte>( checked(width * height * 4) );

        // Every transform moves a fixed number of bytes through the buffer for a step right and for a step down in the upright image.
        var start = Offset( layout, 0, 0 );
        var right = Offset( layout, 1, 0 ) - start;
        var down = Offset( layout, 0, 1 ) - start;
        var (swaps, tenBit) = (layout.Swaps, layout.IsTenBit);
        if ( right == sizeof( uint ) && !tenBit )
        {
            for ( var row = 0; row < height; row++ )
            {
                var stored = source.Slice( start + row * down, width * 4 );
                var upright = pixels.AsSpan( row * width * 4, width * 4 );
                OpaqueRow( stored, upright, swaps );
            }

            return new( width, height, pixels );
        }

        var output = MemoryMarshal.Cast<byte, uint>( pixels.AsSpan( ) );
        for ( var y = 0; y < height; y++ )
        {
            var stored = start + y * down;
            foreach ( ref var pixel in output.Slice( y * width, width ) )
            {
                pixel = Bgra( BinaryPrimitives.ReadUInt32LittleEndian( source[stored..] ), swaps, tenBit );
                stored += right;
            }
        }

        return new( width, height, pixels );
    }

    /// <summary>One upright pixel, read where the buffer holds it.</summary>
    internal static Rgba Sample( ReadOnlySpan<byte> source, CaptureLayout layout, int x, int y )
    {
        var (width, height) = layout.Upright;
        ArgumentOutOfRangeException.ThrowIfNegative( x );
        ArgumentOutOfRangeException.ThrowIfNegative( y );
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual( x, width );
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual( y, height );
        var bgra = Bgra( Read( source, layout, x, y ), layout.Swaps, layout.IsTenBit );

        return new( ( byte ) (bgra >> 16), ( byte ) (bgra >> 8), ( byte ) bgra );
    }

    private static uint Read( ReadOnlySpan<byte> source, CaptureLayout layout, int x, int y ) =>
        BinaryPrimitives.ReadUInt32LittleEndian( source[Offset( layout, x, y )..] );

    /// <summary>Where the buffer holds an upright pixel, in bytes from its start.</summary>
    private static int Offset( CaptureLayout layout, int x, int y )
    {
        var (width, height) = layout.Upright;
        var (column, row) = CaptureOrientation.ToBuffer( x, y, width, height, layout.Transform, layout.YInvert );

        return row * layout.Stride + column * 4;
    }

    private static uint Bgra( uint pixel, bool swap, bool tenBit ) => Bgra( tenBit ? EightBit( pixel ) : pixel, swap );

    /// <summary>The top eight of the ten bits of each colour, one colour to a byte, in the order they were in.</summary>
    private static uint EightBit( uint pixel ) => ((pixel >> 6) & 0x00FF0000) | ((pixel >> 4) & 0x0000FF00) | ((pixel >> 2) & 0x000000FF);

    private static uint Bgra( uint pixel, bool swap ) =>
        swap ? (pixel & 0x0000FF00) | ((pixel & 0xFF) << 16) | ((pixel >> 16) & 0xFF) | OpaqueAlpha : pixel | OpaqueAlpha;

    /// <summary>
    /// Copies one row as opaque BGRA in a single pass, four pixels at a time with portable 128-bit vectors: red and blue swap where the
    /// format stores red first, and alpha is set.
    /// </summary>
    private static void OpaqueRow( ReadOnlySpan<byte> input, Span<byte> output, bool swap )
    {
        var index = 0;
        if ( Vector128.IsHardwareAccelerated )
        {
            var alpha = Vector128
                .Create( OpaqueAlpha )
                .AsByte( );

            // Red and blue trade places in each pixel; green and alpha stay. Built here from constants, it compiles to one byte shuffle.
            var redBlueSwapped = Vector128.Create( ( byte ) 2, 1, 0, 3, 6, 5, 4, 7, 10, 9, 8, 11, 14, 13, 12, 15 );
            for ( ; index + Vector128<byte>.Count <= input.Length; index += Vector128<byte>.Count )
            {
                var pixels = Vector128.Create( input[index..] );
                if ( swap )
                {
                    pixels = Vector128.Shuffle( pixels, redBlueSwapped );
                }

                (pixels | alpha).CopyTo( output[index..] );
            }
        }

        for ( ; index < input.Length; index += sizeof( uint ) )
        {
            var pixel = BinaryPrimitives.ReadUInt32LittleEndian( input[index..] );
            BinaryPrimitives.WriteUInt32LittleEndian( output[index..], Bgra( pixel, swap ) );
        }
    }
}
