using SharpMarker.Domain;
using SharpMarker.Rendering;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

public sealed class RasterBandsTests
{
    [Fact]
    public void ASmallPatchOnALargeRasterUsesOneBand( )
    {
        using var target = new SKBitmap( 1200, 1000 );
        Assert.Equal( Math.Min( 4, Environment.ProcessorCount ), RasterBands.BandCount( target ) );
        Assert.Equal( 1, RasterBands.BandCount( target, [new( 3, 4, 23, 44 )] ) );
    }

    /// <summary>A half-pixel shift at 1:1 repeats a row's edge pixel at its end rather than reading past the row into the next one.</summary>
    [Fact]
    public void AHalfPixelShiftAtOneToOneStaysInsideEachRow( )
    {
        using var source = new SKBitmap( 4, 2, SKColorType.Bgra8888, SKAlphaType.Premul );
        for ( var y = 0; y < source.Height; y++ )
        {
            for ( var x = 0; x < source.Width; x++ )
            {
                source.SetPixel( x, y, new( ( byte ) (10 + x), ( byte ) (100 * y), 0 ) );
            }
        }

        source.SetImmutable( );
        using var image = SKImage.FromBitmap( source );
        using var target = new SKBitmap( source.Info );

        RasterBands.Draw( image, target, -0.5f, 0, 1, SKFilterMode.Nearest );

        Assert.Equal( source.GetPixel( 3, 0 ), target.GetPixel( 3, 0 ) );
    }

    [Theory]
    [InlineData( 1, -17, 9, false )]
    [InlineData( 2, -19, 11, false )]
    [InlineData( 1, -17, 9, true )]
    [InlineData( 2, -19, 11, true )]
    public void DisjointBandsMatchNativeNearestAcrossAlphaAndOddRowEdges( float ratio, float left, float top, bool partial )
    {
        using var source = new SKBitmap( 1539, 769, SKColorType.Bgra8888, SKAlphaType.Premul );
        for ( var y = 0; y < source.Height; y++ )
        {
            for ( var x = 0; x < source.Width; x++ )
            {
                source.SetPixel( x, y, new( ( byte ) x, ( byte ) y, ( byte ) (x + y), ( byte ) (x % 127) ) );
            }
        }

        source.SetImmutable( );
        using var image = SKImage.FromBitmap( source );
        using var expected = new SKBitmap( source.Info );
        using var actual = new SKBitmap( source.Info );
        expected.Erase( SKColors.CadetBlue );
        actual.Erase( SKColors.CadetBlue );
        using ( var canvas = new SKCanvas( expected ) )
        {
            if ( partial )
            {
                using var builder = new SKPathBuilder( );
                builder.AddRect( new( 10, 21, 211, 315 ) );
                builder.AddRect( new( 900, 501, 1500, 761 ) );
                using var path = builder.Detach( );
                canvas.ClipPath( path, antialias: false );
            }

            using var paint = new SKPaint { BlendMode = SKBlendMode.Src };
            canvas.Translate( left, top );
            canvas.Scale( ratio );
            canvas.DrawImage( image, 0, 0, new SKSamplingOptions( ), paint );
        }

        IReadOnlyList<Rect2>? damage = partial ? [new( 10, 21, 211, 315 ), new( 900, 501, 1500, 761 )] : null;
        RasterBands.Draw( image, actual, left, top, ratio, SKFilterMode.Nearest,
            damage );

        Assert.Equal( expected.Bytes, actual.Bytes );
    }

    [Fact]
    public void RepeatedNearestMotionDoesNotAllocateAWidthSizedMapPerFrame( )
    {
        using var source = new SKBitmap( 4608, 3, SKColorType.Bgra8888, SKAlphaType.Premul );
        source.Erase( SKColors.CadetBlue );
        source.SetImmutable( );
        using var image = SKImage.FromBitmap( source );
        using var target = new SKBitmap( source.Info );
        RasterBands.Draw( image, target, 0, 0, 1.1f, SKFilterMode.Nearest );
        var bytes = AllocationMeasurement.Minimum( ( ) =>
        {
            for ( var index = 0; index < 30; index++ )
            {
                RasterBands.Draw( image, target, -index, 0, 1.1f, SKFilterMode.Nearest );
            }
        } );

        Assert.InRange( bytes, 0, 30 * 12 * 1024 );
    }

    [Fact]
    public void LinearSharpBandsMatchOneNativeCanvasWithFractionalTransformsAndAlpha( )
    {
        using var source = new SKBitmap( 517, 393, SKColorType.Bgra8888, SKAlphaType.Premul );
        for ( var y = 0; y < source.Height; y++ )
        {
            for ( var x = 0; x < source.Width; x++ )
            {
                source.SetPixel( x, y, new( ( byte ) (x * 13), ( byte ) (y * 17), 120, ( byte ) (x * 3 + y) ) );
            }
        }

        source.SetImmutable( );
        using var image = SKImage.FromBitmap( source );
        using var expected = new SKBitmap( 1539, 769, SKColorType.Bgra8888, SKAlphaType.Premul );
        using var actual = new SKBitmap( expected.Info );

        void Paint( SKCanvas canvas )
        {
            canvas.Clear( SKColors.DarkSlateBlue );
            canvas.Scale( 1.25f );
            canvas.Translate( -19.125f, -27.375f );
            canvas.Scale( 1.0375f );
            using var paint = new SKPaint { IsAntialias = true };
            canvas.DrawImage( image, SKRect.Create( image.Width, image.Height ), SKRect.Create( 11.25f, 9.75f, 1200, 600 ),
                new SKSamplingOptions( SKFilterMode.Linear ), paint );
        }

        using ( var canvas = new SKCanvas( expected ) )
        {
            Paint( canvas );
        }

        RasterBands.Paint( actual, Paint );
        Assert.Equal( expected.Bytes, actual.Bytes );
    }
}
