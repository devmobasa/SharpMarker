using SharpMarker.Domain;
using SharpMarker.Rendering.Painters;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>
/// The chrome's light theme (<c>ui.theme</c> light): the panels, menus, toolbar, status line and radial menu in near-white with near-black
/// text, the dark goldens unchanged; and the still forms reduced motion paints, a scan without its band and a laser trail that does not fade.
/// </summary>
[Collection( "Rendering frame budgets" )]
public sealed partial class ChromeThemePaintingTests
{
    private const int WarmupPaints = 100;

    private const int MeasuredPaints = 200;

    public static TheoryData<string, int> LightPanels
    {
        get
        {
            var cases = new TheoryData<string, int>( );
            string[] names =
            [
                "toolbar", "menu", "palette", "help", "toolbar-popup", "status-bar", "radial-menu", "tooltip", "picker", "properties", "boards",
                "prompt", "sessions", "widgets", "loupe", "regions", "tool-preview", "notice-buttons", "result-buttons", "palette-match", "warning"
            ];

            foreach ( var name in names )
            {
                cases.Add( name, 1 );
            }

            foreach ( var name in new[] { "picker", "loupe", "regions", "tool-preview", "notice-buttons", "toolbar-popup", "palette-match", "warning" } )
            {
                cases.Add( name, 2 );
            }

            cases.Add( "toolbar", 2 );
            cases.Add( "menu", 2 );
            cases.Add( "result-buttons", 2 );

            return cases;
        }
    }

    [Theory]
    [MemberData( nameof( LightPanels ) )]
    [Trait( "Category", "Linux" )]
    public void TheLightThemeHasStablePixels( string name, int scale )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text, lightChrome: ( ) => true );
        var (frame, size) = ThemeModel( name, text );
        using var actual = new SKBitmap( ( int ) size.Width * scale, ( int ) size.Height * scale, SKColorType.Rgba8888, SKAlphaType.Premul );
        composer.Render( actual, frame, new( size ), scale );

        GoldenTests.Compare( "light-" + name + "-" + scale + ".png", actual );
    }

    [Fact]
    public void TheLightMenuIsNearWhiteWithNearBlackText( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text, lightChrome: ( ) => true );
        var (frame, size) = GoldenTests.Model( "menu", text );
        using var actual = new SKBitmap( ( int ) size.Width, ( int ) size.Height, SKColorType.Rgba8888, SKAlphaType.Premul );
        composer.Render( actual, frame, new( size ) );
        var panel = frame
            .Single( node => node.Key.Owner.StartsWith( TestNodeNames.Menu, StringComparison.Ordinal ) &&
                             node.Payload is WidgetVisual { Kind: WidgetKind.Panel } ).Bounds;

        Assert.Equal( new SKColor( 255, 255, 255 ), actual.GetPixel( ( int ) panel.Left + 3, ( int ) panel.Top + 10 ) );
        var darkest = Darkest( actual, panel );
        Assert.True( darkest.Red < 60 && darkest.Green < 60 && darkest.Blue < 60, "The menu's text is dark: " + darkest );
    }

    [Fact]
    public void SwitchingTheThemeRepaintsTheChromeThatDidNotChange( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        var light = false;
        using var composer = new FrameComposer( text, lightChrome: ( ) => light );
        using var fresh = new FrameComposer( text, lightChrome: ( ) => true );
        var (frame, size) = GoldenTests.Model( "toolbar", text );
        using var switched = new SKBitmap( ( int ) size.Width, ( int ) size.Height, SKColorType.Rgba8888, SKAlphaType.Premul );
        using var expected = new SKBitmap( ( int ) size.Width, ( int ) size.Height, SKColorType.Rgba8888, SKAlphaType.Premul );
        composer.Render( switched, frame, new( size ) );
        var dark = switched.Bytes;

        light = true;
        composer.Render( switched, frame, new( size ) );
        fresh.Render( expected, frame, new( size ) );

        Assert.NotEqual( dark, switched.Bytes );
        Assert.Equal( expected.Bytes, switched.Bytes );
    }

    [Fact]
    public void RepaintingWarmedLightChromeDoesNotAllocate( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var painter = new ChromePainter( text ) { Light = true };
        var (frame, size) = GoldenTests.Model( "status-bar", text );
        using var pixels = new SKBitmap( ( int ) size.Width, ( int ) size.Height );
        using var canvas = new SKCanvas( pixels );
        DisplayNode[] chrome = [.. frame.Where( node => node.Payload is StatusVisual or ChipVisual or string )];
        Assert.NotEmpty( chrome );

        for ( var index = 0; index < WarmupPaints; index++ )
        {
            PaintAll( painter, canvas, chrome );
        }

        var bytes = AllocationMeasurement.Minimum( ( ) =>
        {
            for ( var index = 0; index < MeasuredPaints; index++ )
            {
                PaintAll( painter, canvas, chrome );
            }
        } );

        Assert.Equal( 0, bytes );
    }

    [Theory]
    [InlineData( 1 )]
    [InlineData( 2 )]
    public void ReducedMotionPaintsAStillScanAndASolidLaserTrail( int scale )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        var scan = new TextScanVisual( 0.5f ) { Still = true };
        var laser = new PresentationVisual( PresentationKind.Laser, new( 360, 110 ), 10, 1 )
        {
            Trail = [new( 240, 60 ), new( 280, 80 ), new( 320, 95 ), new( 360, 110 )],
            TrailFades = false
        };

        var frame = ComposerTests
            .Frame( [ComposerTests.Box( 70, 80 )] )
            .Add( new( new( NodeLayer.Overlay, "text-scan", 0 ), new( 30, 160, 200, 260 ), NodeSpace.Screen, scan ) )
            .Add( new( new( NodeLayer.Presentation, "laser", 0 ), new( 220, 40, 390, 140 ), NodeSpace.Screen, laser ) );

        var size = new Size2( 400, 300 );
        using var actual = new SKBitmap( ( int ) size.Width * scale, ( int ) size.Height * scale, SKColorType.Rgba8888, SKAlphaType.Premul );
        composer.Render( actual, frame, new( size ), scale );

        // The trail's oldest segment is as strong as its newest, and no band brightens the middle of the scanned region.
        Assert.Equal( actual.GetPixel( 255 * scale, 67 * scale ), actual.GetPixel( 340 * scale, ( int ) (102.5f * scale) ) );
        Assert.Equal( actual.GetPixel( 115 * scale, 170 * scale ), actual.GetPixel( 115 * scale, 210 * scale ) );
        GoldenTests.Compare( "reduced-motion-" + scale + ".png", actual );
    }

    private static void PaintAll( ChromePainter painter, SKCanvas canvas, DisplayNode[] nodes )
    {
        foreach ( var node in nodes )
        {
            painter.Paint( canvas, node );
        }
    }

    private static SKColor Darkest( SKBitmap pixels, Rect2 bounds )
    {
        var darkest = SKColors.White;
        for ( var y = ( int ) bounds.Top; y < ( int ) bounds.Bottom; y++ )
        {
            for ( var x = ( int ) bounds.Left; x < ( int ) bounds.Right; x++ )
            {
                var pixel = pixels.GetPixel( x, y );
                if ( pixel.Red + pixel.Green + pixel.Blue < darkest.Red + darkest.Green + darkest.Blue )
                {
                    darkest = pixel;
                }
            }
        }

        return darkest;
    }
}
