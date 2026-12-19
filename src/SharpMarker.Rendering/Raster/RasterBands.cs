using System.Runtime.InteropServices;
using SharpMarker.Domain;
using SkiaSharp;

namespace SharpMarker.Rendering;

/// <summary>Disjoint row workers share frozen source pixels. Fallback canvases and paints remain worker-local.</summary>
internal static class RasterBands
{
    private const int MinimumParallelPixels = 1024 * 1024;

    internal static int BandCount( SKBitmap target, IReadOnlyList<Rect2>? damage = null )
    {
        if ( ( long ) target.Width * target.Height < MinimumParallelPixels )
        {
            return 1;
        }

        if ( damage is not null )
        {
            // Indexed, so the render path does not box the list's enumerator.
            double area = 0;
            for ( var index = 0; index < damage.Count; index++ )
            {
                var box = damage[index];
                var width = Math.Max( 0, Math.Min( target.Width, box.Right ) - Math.Max( 0, box.Left ) );
                var height = Math.Max( 0, Math.Min( target.Height, box.Bottom ) - Math.Max( 0, box.Top ) );
                area += width * ( double ) height;
            }

            if ( area < MinimumParallelPixels )
            {
                return 1;
            }
        }

        return Math.Min( 4, Environment.ProcessorCount );
    }

    [ThreadStatic] private static int[]? _indices;

    internal static void Draw( SKImage image, SKBitmap target, float left, float top, float ratio, SKFilterMode filter, IReadOnlyList<Rect2>? damage = null )
    {
        var count = BandCount( target, damage );
        if ( filter == SKFilterMode.Nearest && image.PeekPixels( ) is { } source )
        {
            using ( source )
            {
                if ( source.ColorType == target.ColorType && source.AlphaType == target.AlphaType && source.BytesPerPixel == 4 )
                {
                    Nearest( source, target, left, top, ratio, damage, count );
                    target.NotifyPixelsChanged( );

                    return;
                }
            }
        }

        Paint( target, count, canvas =>
        {
            if ( damage is not null )
            {
                using var builder = new SKPathBuilder( );
                for ( var index = 0; index < damage.Count; index++ )
                {
                    builder.AddRect( RenderPrimitives.Rect( damage[index] ) );
                }

                using var path = builder.Detach( );
                canvas.ClipPath( path, antialias: false );
            }

            using var paint = new SKPaint { BlendMode = SKBlendMode.Src };
            canvas.Translate( left, top );
            canvas.Scale( ratio );
            canvas.DrawImage( image, 0, 0, new SKSamplingOptions( filter, SKMipmapMode.None ), paint );
        } );
    }

    internal static void Paint( SKBitmap target, Action<SKCanvas> paint ) => Paint( target, BandCount( target ), paint );

    private static void Paint( SKBitmap target, int count, Action<SKCanvas> paint )
    {
        var info = target.Info;
        var pixels = target.GetPixels( );
        var stride = target.RowBytes;
        RunBands( count, band =>
        {
            // Keep the full device coordinate system so Skia's sampling matrix is identical in every band.
            // Only the disjoint clip rows can be written. Each wrapper, canvas and paint belongs to its worker.
            using var surface = SKSurface.Create( info, pixels, stride ) ?? throw new InvalidOperationException( "Unable to wrap the disjoint raster band." );
            var canvas = surface.Canvas;
            canvas.ClipRect( new( 0, info.Height * band / count, info.Width, info.Height * (band + 1) / count ) );
            paint( canvas );
            canvas.Flush( );
        } );

        target.NotifyPixelsChanged( );
    }

    private static void RunBands( int count, Action<int> paint )
    {
        if ( count == 1 )
        {
            paint( 0 );

            return;
        }

        Parallel.For( 0, count, paint );
    }

    private static void Nearest( SKPixmap source, SKBitmap target, float left, float top, float ratio, IReadOnlyList<Rect2>? damage,
        int count )
    {
        var firstX = Math.Clamp( ( int ) MathF.Floor( left + 0.5f ), 0, target.Width );
        var lastX = Math.Clamp( ( int ) MathF.Floor( left + source.Width * ratio + 0.5f ), 0, target.Width );
        var firstY = Math.Clamp( ( int ) MathF.Floor( top + 0.5f ), 0, target.Height );
        var lastY = Math.Clamp( ( int ) MathF.Floor( top + source.Height * ratio + 0.5f ), 0, target.Height );

        // All row workers finish before the owner can reuse this per-thread scratch map.
        var indices = _indices;
        if ( indices is null || indices.Length < target.Width )
        {
            _indices = indices = new int[target.Width];
        }

        for ( var x = firstX; x < lastX; x++ )
        {
            indices[x] = Math.Clamp( ( int ) ((x + 0.5f - left) / ratio), 0, source.Width - 1 );
        }

        if ( firstX >= lastX || firstY >= lastY )
        {
            return;
        }

        var sourceWidth = source.Width;
        var sourceHeight = source.Height;
        var targetWidth = target.Width;
        var sourceStride = source.RowBytes;
        var targetStride = target.RowBytes;
        RunBands( count, band =>
        {
            var begin = firstY + (lastY - firstY) * band / count;
            var end = firstY + (lastY - firstY) * (band + 1) / count;
            var sourceBytes = source.GetPixelSpan( );
            var targetBytes = target.GetPixelSpan( );

            void CopyRegion( ReadOnlySpan<byte> sourcePixels, Span<byte> targetPixels, int first, int last, int beginRow, int endRow )
            {
                // At 1:1 a row is one copy, unless a half-pixel shift leaves its last pixels past the source's edge: they repeat the edge pixel.
                var copiesRows = ratio == 1 && indices[first] + (last - first) <= sourceWidth;
                var spanLength = last - first;
                var sourceStart = indices[first];
                var map = indices.AsSpan( first, spanLength );
                for ( var y = beginRow; y < endRow; y++ )
                {
                    var sourceY = Math.Clamp( ( int ) ((y + 0.5f - top) / ratio), 0, sourceHeight - 1 );
                    var input = MemoryMarshal.Cast<byte, int>( sourcePixels.Slice( sourceY * sourceStride, sourceWidth * sizeof( int ) ) );
                    var output = MemoryMarshal.Cast<byte, int>( targetPixels.Slice( y * targetStride, targetWidth * sizeof( int ) ) );
                    var outputRow = output.Slice( first, spanLength );
                    if ( copiesRows )
                    {
                        input
                            .Slice( sourceStart, spanLength )
                            .CopyTo( outputRow );

                        continue;
                    }

                    for ( var index = 0; index < outputRow.Length; index++ )
                    {
                        outputRow[index] = input[map[index]];
                    }
                }
            }

            if ( damage is null )
            {
                CopyRegion( sourceBytes, targetBytes, firstX, lastX, begin, end );
            }
            else
            {
                for ( var index = 0; index < damage.Count; index++ )
                {
                    var box = damage[index];
                    var first = Math.Max( firstX, ( int ) box.Left );
                    var last = Math.Min( lastX, ( int ) box.Right );
                    var row = Math.Max( begin, ( int ) box.Top );
                    var endRow = Math.Min( end, ( int ) box.Bottom );
                    if ( last > first && endRow > row )
                    {
                        CopyRegion( sourceBytes, targetBytes, first, last, row, endRow );
                    }
                }
            }
        } );
    }
}
