using SharpMarker.Domain;

namespace SharpMarker.WindowsProof;

internal static unsafe class WindowsCapturePixels
{
    private const int BytesPerPixel = 4;

    // A one-display SDR capture may include an 8K or an ultrawide output.
    private const int MaximumPixels = 40_000_000;

    internal static bool ValidContent( int width, int height, uint textureWidth, uint textureHeight ) =>
        width > 0 && height > 0 && width <= textureWidth && height <= textureHeight && ( long ) width * height <= MaximumPixels;

    internal static RasterPixels? Copy( nint address, uint pitch, int width, int height, CancellationToken stop )
    {
        if ( address == 0 || !ValidContent( width, height, uint.MaxValue, uint.MaxValue ) ||
             pitch < width * BytesPerPixel || ( long ) pitch * height > int.MaxValue )
        {
            return null;
        }

        var rowBytes = width * BytesPerPixel;
        var pixels = new byte[rowBytes * height];
        var colored = false;
        for ( var y = 0; y < height; y++ )
        {
            stop.ThrowIfCancellationRequested( );
            var source = new ReadOnlySpan<byte>( ( void* ) (address + ( int ) pitch * y), rowBytes );
            var destination = pixels.AsSpan( rowBytes * y, rowBytes );
            source.CopyTo( destination );
            for ( var pixel = 0; pixel < rowBytes; pixel += BytesPerPixel )
            {
                colored |= (destination[pixel] | destination[pixel + 1] | destination[pixel + 2]) != 0;
                destination[pixel + 3] = byte.MaxValue;
            }
        }

        // WGC does not identify a protected all-black monitor frame separately from a true black display.
        return colored ? new( width, height, pixels ) : null;
    }
}
