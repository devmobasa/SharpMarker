using System.Numerics;
using System.Runtime.InteropServices;
using SkiaSharp;

namespace Wayscriber.Rendering.Painters;

/// <summary>
/// The blocks a filter averages its sample into. A blur does so twice, into <paramref name="First"/> and then <paramref name="Second"/> blocks
/// across and down the whole sample; a pixelation into squares of <paramref name="Side"/> pixels, and has none of the others.
/// </summary>
internal readonly record struct BlockGrid( SKSizeI First, SKSizeI Second, int Side );

/// <summary>What a blur or pixelate filter does with the sample of what lies below it: averages it into blocks and paints them.</summary>
internal sealed class FilterBlocks( CancellationToken stop )
{
    /// <summary>What single precision may add to a side that is a whole number of pixels.</summary>
    private const float SideTolerance = 0.001f;

    internal SKColor Average( SKImage source, SKRectI region )
    {
        using var pixmap = PeekPixels( source );

        return Average( pixmap.GetPixelSpan( ), pixmap.RowBytes, region );
    }

    private SKColor Average( ReadOnlySpan<byte> bytes, int rowBytes, SKRectI region )
    {
        var mask = new Vector<uint>( 255 );
        long red = 0;
        long green = 0;
        long blue = 0;
        long alpha = 0;
        for ( var y = region.Top; y < region.Bottom; y++ )
        {
            stop.ThrowIfCancellationRequested( );
            var row = MemoryMarshal.Cast<byte, uint>( bytes.Slice( y * rowBytes + region.Left * 4, region.Width * 4 ) );
            var r = Vector<uint>.Zero;
            var g = Vector<uint>.Zero;
            var b = Vector<uint>.Zero;
            var a = Vector<uint>.Zero;
            var x = 0;
            for ( ; x <= row.Length - Vector<uint>.Count; x += Vector<uint>.Count )
            {
                var packed = new Vector<uint>( row.Slice( x ) );
                b += packed & mask;
                g += (packed >> 8) & mask;
                r += (packed >> 16) & mask;
                a += packed >> 24;
            }

            red += Vector.Sum( r );
            green += Vector.Sum( g );
            blue += Vector.Sum( b );
            alpha += Vector.Sum( a );
            for ( ; x < row.Length; x++ )
            {
                var packed = row[x];
                blue += packed & 255;
                green += (packed >> 8) & 255;
                red += (packed >> 16) & 255;
                alpha += packed >> 24;
            }
        }

        return alpha == 0 ? SKColors.Black : new SKColor( ( byte ) (red * 255 / alpha), ( byte ) (green * 255 / alpha), ( byte ) (blue * 255 / alpha) );
    }

    /// <summary>A blur's blocks for a sample of this size, about <paramref name="primary"/> and then <paramref name="secondary"/> pixels each.</summary>
    internal static BlockGrid Averaged( int width, int height, float primary, float secondary )
    {
        var first = Blocks( new( width, height ), primary );

        return new( first, Blocks( first, secondary / primary ), 0 );
    }

    /// <summary>A pixelation's blocks at this strength, from 0 to 1.</summary>
    internal static BlockGrid Pixelated( float normalized ) =>
        new( default, default, ( int ) MathF.Round( 4 + 44 * normalized, MidpointRounding.AwayFromZero ) );

    private static SKSizeI Blocks( SKSizeI size, float side )
    {
        var divisor = MathF.Max( 1, side );

        return new( Math.Max( 1, ( int ) MathF.Ceiling( size.Width / divisor ) ), Math.Max( 1, ( int ) MathF.Ceiling( size.Height / divisor ) ) );
    }

    private static SKImage Reduced( SKImage source, SKSizeI blocks )
    {
        using var surface = CreateSurface( blocks.Width, blocks.Height );
        surface.Canvas.DrawImage( source, SKRect.Create( blocks.Width, blocks.Height ), new SKSamplingOptions( SKFilterMode.Linear ) );

        return surface.Snapshot( );
    }

    internal static SKSurface CreateSurface( int width, int height )
    {
        var surface = SKSurface.Create( new SKImageInfo( width, height, SKColorType.Bgra8888, SKAlphaType.Premul ) );
        if ( surface is null )
        {
            throw new InvalidOperationException( "Unable to allocate a redaction surface." );
        }

        return surface;
    }

    /// <summary>
    /// Paints the blocks at full scale, from a sample that may be smaller. The blocks are those of a full sample or slightly larger, so a smaller
    /// one shows no more detail.
    /// </summary>
    /// <param name="reduction">The scale of the sample as a part of the canvas's.</param>
    /// <param name="average">A blur's tint, the average colour of what it covers.</param>
    internal void Paint( SKCanvas canvas, SKImage source, BlockGrid blocks, float reduction, float normalized, int pad, SKColor average )
    {
        if ( blocks.Side > 0 )
        {
            PaintPixelBlocks( canvas, source, ( int ) MathF.Ceiling( blocks.Side * reduction - SideTolerance ), reduction );

            return;
        }

        using var first = Reduced( source, blocks.First );
        using var second = Reduced( first, blocks.Second );
        var area = SKRect.Create( -pad, -pad, source.Width / reduction, source.Height / reduction );
        canvas.DrawImage( second, area, new SKSamplingOptions( SKFilterMode.Linear ) );

        using var tint = new SKPaint { Color = average.WithAlpha( ( byte ) MathF.Round( 255 * (.05f + .06f * MathF.Pow( normalized, .6f )) ) ) };
        canvas.DrawRect( SKRect.Create( area.Width - 2 * pad, area.Height - 2 * pad ), tint );
    }

    /// <param name="step">The side of a block in the sample.</param>
    private void PaintPixelBlocks( SKCanvas canvas, SKImage source, int step, float reduction )
    {
        var width = Math.Max( 1, (source.Width + step - 1) / step );
        var height = Math.Max( 1, (source.Height + step - 1) / step );
        using var pixmap = PeekPixels( source );
        var input = pixmap.GetPixelSpan( );
        var rowBytes = pixmap.RowBytes;
        using var small = new SKBitmap( width, height, SKColorType.Bgra8888, SKAlphaType.Opaque );
        var output = small.GetPixelSpan( );
        for ( var y = 0; y < height; y++ )
        {
            stop.ThrowIfCancellationRequested( );
            for ( var x = 0; x < width; x++ )
            {
                var region = new SKRectI( x * step, y * step, Math.Min( (x + 1) * step, source.Width ), Math.Min( (y + 1) * step, source.Height ) );
                var color = Average( input, rowBytes, region );
                var destination = y * small.RowBytes + x * 4;
                output[destination] = color.Blue;
                output[destination + 1] = color.Green;
                output[destination + 2] = color.Red;
                output[destination + 3] = 255;
            }
        }

        small.SetImmutable( );
        using var pixels = SKImage.FromBitmap( small );
        canvas.DrawImage( pixels, SKRect.Create( width * step / reduction, height * step / reduction ), new SKSamplingOptions( SKFilterMode.Nearest ) );
    }

    private static SKPixmap PeekPixels( SKImage source )
    {
        var pixmap = source.PeekPixels( );
        if ( pixmap is null || pixmap.ColorType != SKColorType.Bgra8888 )
        {
            pixmap?.Dispose( );

            throw new InvalidOperationException( "Unable to access redaction sample pixels." );
        }

        return pixmap;
    }
}
