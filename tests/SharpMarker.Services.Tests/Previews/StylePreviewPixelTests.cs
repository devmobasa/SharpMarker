using System.Diagnostics;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Services.Previews;

namespace SharpMarker.Services.Tests;

/// <summary>Real painters, not encoded PNGs: contrast, finishing, scale and preset styles at the pixel boundary.</summary>
public sealed class StylePreviewPixelTests( ITestOutputHelper output )
{
    private const int Width = 400;

    private const int Height = 176;

    private const int BytesPerPixel = 4;

    private static readonly EnglishStylePreviewText Text = new( );

    [Theory]
    [InlineData( StylePreviewBoard.Whiteboard )]
    [InlineData( StylePreviewBoard.Blackboard )]
    public void PenRegionContainsTheConfiguredInkOnBothBoards( StylePreviewBoard board )
    {
        using var renderer = new StylePreviewRenderer( );
        var result = renderer.Render( new( ) { Drawing = new( ) { DefaultColor = "red", StrokeHalo = StrokeHalo.Off } }, board, Width, Height, 1, Text );
        var ink = new Rgba( 255, 64, 64 );

        Assert.True( Count( result.Pixels, 20, 85, 232, 165, color => color == ink ) > 100 );
        Assert.Contains( "red pen", result.Description );
    }

    [Theory]
    [InlineData( StrokeHalo.Off, true, false )]
    [InlineData( StrokeHalo.On, false, true )]
    [InlineData( StrokeHalo.Auto, false, true )]
    public void BlackInkWarnsOnlyWhenTheBlackboardHasNoCoveringHalo( StrokeHalo halo, bool warning, bool rim )
    {
        using var renderer = new StylePreviewRenderer( );
        var config = new AppConfig { Drawing = new( ) { DefaultColor = "black", StrokeHalo = halo } };
        var dark = renderer.Render( config, StylePreviewBoard.Blackboard, Width, Height, 1, Text );
        var light = renderer.Render( config, StylePreviewBoard.Whiteboard, Width, Height, 1, Text );

        Assert.Equal( warning, dark.HardToSee );
        Assert.False( light.HardToSee );
        Assert.Equal( rim, Count( dark.Pixels, 20, 85, 232, 165, color => color.R > 180 && color.G > 180 && color.B > 180 ) > 30 );
        if ( halo == StrokeHalo.Auto )
        {
            var off = renderer.Render( config with { Drawing = config.Drawing with { StrokeHalo = StrokeHalo.Off } },
                StylePreviewBoard.Whiteboard, Width, Height, 1, Text );

            Assert.Equal( off.Pixels.Bgra.ToArray( ), light.Pixels.Bgra.ToArray( ) );
        }
    }

    [Fact]
    public void DraftThicknessSmoothingAndScaleChangeTheActualRaster( )
    {
        using var renderer = new StylePreviewRenderer( );
        var config = new AppConfig { Drawing = new( ) { SmoothingPasses = 0 } };
        var original = renderer.Render( config, StylePreviewBoard.Whiteboard, Width, Height, 1, Text ).Pixels;
        var wider = renderer.Render( config with { Drawing = config.Drawing with { DefaultThickness = 12 } },
            StylePreviewBoard.Whiteboard, Width, Height, 1, Text ).Pixels;
        var smooth = renderer.Render( config with { Drawing = config.Drawing with { SmoothingPasses = 4 } },
            StylePreviewBoard.Whiteboard, Width, Height, 1, Text ).Pixels;
        var scaled = renderer.Render( config, StylePreviewBoard.Whiteboard, Width, Height, 2, Text ).Pixels;

        Assert.NotEqual( original.Bgra.ToArray( ), wider.Bgra.ToArray( ) );
        Assert.NotEqual( original.Bgra.ToArray( ), smooth.Bgra.ToArray( ) );
        Assert.Equal( (800, 352, 800 * 352 * 4), (scaled.Width, scaled.Height, scaled.Bgra.Length) );
    }

    [Theory]
    [InlineData( 1.25, 500, 220 )]
    [InlineData( 5.0 / 3, 667, 293 )]
    public void FractionalDisplayScalingRoundsEachPixelDimensionWithoutRejectingTheFrame( double scale, int width, int height )
    {
        using var renderer = new StylePreviewRenderer( );
        var pixels = renderer.Render( new( ), StylePreviewBoard.Whiteboard, Width, Height, scale, Text ).Pixels;

        Assert.Equal( (width, height), (pixels.Width, pixels.Height) );
    }

    [Theory]
    [InlineData( Tool.Pen )]
    [InlineData( Tool.Highlighter )]
    [InlineData( Tool.Arrow )]
    [InlineData( Tool.Line )]
    [InlineData( Tool.Rectangle )]
    [InlineData( Tool.Ellipse )]
    [InlineData( Tool.Text )]
    [InlineData( Tool.Callout )]
    public void PresetSamplesCrossBothBoardsAndUseTheirOwnColourAndOpacity( Tool tool )
    {
        using var renderer = new StylePreviewRenderer( );
        var style = new Style( new( 255, 0, 0 ), 12, new( 0, 200, 0 ), 1, LineCap.Round, LineJoin.Round );
        var slot = new PresetSlot( tool, style, new( new AppConfig( ).Drawing.FontFamily, 20 ) );
        var pixels = renderer.RenderPreset( slot, Width, Height, 1, Text );

        Assert.True( Count( pixels, 50, 20, 200, 160, color => color.R > 200 && color.G < 50 ) > 5 );
        Assert.True( Count( pixels, 200, 20, 350, 160, color => color.R > 200 && color.G < 50 ) > 5 );
        var transparent = renderer.RenderPreset( slot with { Style = style with { Opacity = 0 } }, Width, Height, 1, Text );
        Assert.NotEqual( pixels.Bgra.ToArray( ), transparent.Bgra.ToArray( ) );
        if ( tool == Tool.Rectangle )
        {
            Assert.Equal( new Rgba( 0, 200, 0 ), Pixel( pixels, 180, 80 ) );
        }
    }

    [Fact]
    [Trait( "Category", "Measurement" )]
    public void WarmDrawingPreviewRenderTime( )
    {
        const int warmups = 10;
        const int samples = 40;
        using var renderer = new StylePreviewRenderer( );
        var config = new AppConfig( );
        for ( var index = 0; index < warmups; index++ )
        {
            renderer.Render( config, StylePreviewBoard.Whiteboard, 560, Height, 2, Text );
        }

        var times = new List<double>( );
        for ( var index = 0; index < samples; index++ )
        {
            var watch = Stopwatch.StartNew( );
            renderer.Render( config, StylePreviewBoard.Whiteboard, 560, Height, 2, Text );
            times.Add( watch.Elapsed.TotalMilliseconds );
        }

        times.Sort( );
        output.WriteLine( $"Warm 560 x 176 at 2x: median {times[samples / 2]:F3} ms, mean {times.Average( ):F3} ms; {samples} samples." );
    }

    private static int Count( RasterPixels pixels, int left, int top, int right, int bottom, Func<Rgba, bool> matches )
    {
        var count = 0;
        for ( var y = top; y < bottom; y++ )
        {
            for ( var x = left; x < right; x++ )
            {
                if ( matches( Pixel( pixels, x, y ) ) )
                {
                    count++;
                }
            }
        }

        return count;
    }

    private static Rgba Pixel( RasterPixels pixels, int x, int y )
    {
        var offset = (y * pixels.Width + x) * BytesPerPixel;
        var bytes = pixels.Bgra.Span;

        return new( bytes[offset + 2], bytes[offset + 1], bytes[offset], bytes[offset + 3] );
    }
}
