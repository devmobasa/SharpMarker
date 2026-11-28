using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Rendering.Painters;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

public sealed class PressureTailTests
{
    [Theory]
    [InlineData( 1f, StrokeHalo.Off )]
    [InlineData( 2f, StrokeHalo.On )]
    [InlineData( 5f / 3f, StrokeHalo.Auto )]
    public void MutableTailAtBlockBoundariesRepaintsBothItsOldAndNewCoverage( float scale, StrokeHalo halo )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        var image = ScenePngBuilder.Image( 400, 300, PngColor.Rgba, ( _, y ) => y % 30 < 15 ? SKColors.Black : SKColors.White );
        using var composer = new FrameComposer( text, _ => image, colors: ( ) => InkColors.For( ColorProfile.Normal, halo ) );
        using var actual = new SKBitmap( ( int ) MathF.Round( 400 * scale ), ( int ) MathF.Round( 300 * scale ), SKColorType.Bgra8888, SKAlphaType.Premul );
        using var expected = new SKBitmap( actual.Info );
        var prototype = PressurePaintingTests.Stroke( ) with { Placement = new( new( 50, 150 ), 0 ), Points = [new( 0, 0 )], Pressure = null };
        var points = new List<Point2>( );
        var fractions = new List<float>( );
        var view = new Viewport( new( 400, 300 ) );
        var backdrop = new Backdrop( new( 0, 0, 0 ), null );
        if ( halo == StrokeHalo.Auto )
        {
            backdrop = Backdrop.Of( BoardLook.Transparent, new ImageBackground( new( new string( 'd', 64 ) ) ) { Frame = new( 0, 0, 400, 300 ) } );
        }

        foreach ( var count in new[] { 31, 32, 33, 63, 64, 65, 95, 96, 97 } )
        {
            while ( points.Count < count )
            {
                points.Add( new( points.Count * 3, 15 * MathF.Sin( points.Count / 3f ) ) );
                fractions.Add( .25f );
            }

            foreach ( var fraction in new[] { 1f, .15f, .8f, .05f } )
            {
                fractions[^1] = fraction;
                var ink = Visual( prototype, [.. points], [.. fractions] );
                var frame = ComposerTests.Frame( [], PressurePaintingTests.LiveNode( ink ), backdrop: backdrop );
                composer.Render( actual, frame, view, scale );
                using var fresh = new FrameComposer( text, _ => image, colors: ( ) => InkColors.For( ColorProfile.Normal, halo ) );
                fresh.Render( expected, frame, view, scale, forceFull: true );
                AssertSamePixels( expected, actual, $"scale={scale}, halo={halo}, count={count}, fraction={fraction}" );
            }
        }
    }

    private static void AssertSamePixels( SKBitmap expected, SKBitmap actual, string context )
    {
        if ( expected.Bytes.AsSpan( ).SequenceEqual( actual.Bytes ) )
        {
            return;
        }

        var differences = new List<Point2>( );
        var maximum = 0;
        for ( var y = 0; y < actual.Height; y++ )
        {
            for ( var x = 0; x < actual.Width; x++ )
            {
                if ( expected.GetPixel( x, y ) != actual.GetPixel( x, y ) )
                {
                    differences.Add( new( x, y ) );
                    var before = expected.GetPixel( x, y );
                    var after = actual.GetPixel( x, y );
                    maximum = Math.Max( maximum, Math.Abs( before.Red - after.Red ) );
                    maximum = Math.Max( maximum, Math.Abs( before.Green - after.Green ) );
                    maximum = Math.Max( maximum, Math.Abs( before.Blue - after.Blue ) );
                    maximum = Math.Max( maximum, Math.Abs( before.Alpha - after.Alpha ) );
                }
            }
        }

        if ( differences.Count > 0 )
        {
            var first = differences[0];
            var before = expected.GetPixel( ( int ) first.X, ( int ) first.Y );
            var after = actual.GetPixel( ( int ) first.X, ( int ) first.Y );
            var left = differences.Min( point => point.X );
            var right = differences.Max( point => point.X );
            var top = differences.Min( point => point.Y );
            var bottom = differences.Max( point => point.Y );
            var detail = $"{differences.Count} differences, max={maximum}, bounds=({left},{top})..({right},{bottom}); {first}: {before} vs {after}";
            Assert.Fail( $"{context}: {detail}" );
        }
    }

    internal static InkVisual Visual( StrokeShape prototype, ImmutableArray<Point2> points, ImmutableArray<float> fractions )
    {
        const int blockSize = 32;
        var sealedCount = (points.Length - 1) / blockSize * blockSize;
        InkBlock? blocks = null;
        for ( var first = 0; first < sealedCount; first += blockSize )
        {
            blocks = new( points.Slice( first, blockSize ), blocks ) { Pressure = fractions.Slice( first, blockSize ) };
        }

        return new( prototype, blocks, points[sealedCount..] ) { TailPressure = fractions[sealedCount..] };
    }
}
