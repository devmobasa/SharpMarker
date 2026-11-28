using System.Collections.Immutable;
using SharpMarker.Domain;

namespace SharpMarker.DesktopPreview;

internal static class DamageCopy
{
    internal static long CopyRegions( ReadOnlySpan<byte> source, int sourceStride, Span<byte> destination, int destinationStride,
        int width, int height, Rect2? damage, ImmutableArray<Rect2> regions, bool initialize )
    {
        if ( initialize || damage is not { } bounds || regions.Length < 2 )
        {
            return Copy( source, sourceStride, destination, destinationStride, width, height, damage, initialize );
        }

        var union = Pixels( bounds, width, height ).Area;
        long separate = 0;
        foreach ( var region in regions )
        {
            separate += Pixels( region, width, height ).Area;
        }

        if ( separate >= union )
        {
            return Copy( source, sourceStride, destination, destinationStride, width, height, damage );
        }

        long copied = 0;
        foreach ( var region in regions )
        {
            copied += Copy( source, sourceStride, destination, destinationStride, width, height, region );
        }

        return copied;
    }

    internal static long Copy( ReadOnlySpan<byte> source, int sourceStride, Span<byte> destination, int destinationStride,
        int width, int height, Rect2? damage, bool initialize = false )
    {
        if ( initialize )
        {
            damage = new( 0, 0, width, height );
        }

        if ( damage is not { } area || area.Width <= 0 || area.Height <= 0 )
        {
            return 0;
        }

        var (left, top, right, bottom) = Pixels( area, width, height );
        var rowBytes = (right - left) * PreviewSizes.BytesPerPixel;
        for ( var y = top; y < bottom; y++ )
        {
            source.Slice( y * sourceStride + left * PreviewSizes.BytesPerPixel, rowBytes )
                .CopyTo( destination.Slice( y * destinationStride + left * PreviewSizes.BytesPerPixel, rowBytes ) );
        }

        return ( long ) rowBytes * Math.Max( 0, bottom - top );
    }

    private static PixelBounds Pixels( Rect2 area, int width, int height ) => new(
        ( int ) Math.Clamp( Math.Floor( area.Left ), 0, width ),
        ( int ) Math.Clamp( Math.Floor( area.Top ), 0, height ),
        ( int ) Math.Clamp( Math.Ceiling( area.Right ), 0, width ),
        ( int ) Math.Clamp( Math.Ceiling( area.Bottom ), 0, height ) );

    private readonly record struct PixelBounds( int Left, int Top, int Right, int Bottom )
    {
        internal long Area => ( long ) Math.Max( 0, Right - Left ) * Math.Max( 0, Bottom - Top );
    }
}
