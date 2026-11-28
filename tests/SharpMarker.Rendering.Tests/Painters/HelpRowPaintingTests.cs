using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Rendering.Painters;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>Help lists keys as the palette and the canvas menu do, and its rows keep their plates inside the panel.</summary>
public sealed class HelpRowPaintingTests
{
    private const int Width = 800;

    private const int Height = 600;

    private const int Scale = 2;

    /// <summary>Where the scroll bar runs along a row's right end, in points from that end.</summary>
    private const float ScrollBarReach = 5;

    /// <summary>How much bluer than red a pixel of the accent's ring is.</summary>
    private const int AccentBlueMargin = 60;

    /// <summary>How far above and below a row's middle a keycap is still plain fill, clear of its letters, in points.</summary>
    private const float FillReach = 8;

    /// <summary>A point inside a row's plate and before its label, in points from the row's left end.</summary>
    private const float PlateProbe = 6;

    /// <summary>The light tint of the accent that menus draw their checks in.</summary>
    private static readonly SKColor CheckTint = new( 110, 165, 240 );

    private const int TintTolerance = 40;

    private const int MinimumCheckPixels = 20;

    [Fact]
    public void EachKeyOfAHelpRowHasAKeycapOfItsOwnAsTallAsThePalettes( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        var (bitmap, nodes) = RenderHelp( text );
        using var _ = bitmap;
        var row = Row( nodes, "Pen tool" );

        Assert.Equal( "F / Left + drag", Assert.IsType<WidgetVisual>( row.Payload ).Shortcut );
        var keycaps = KeycapRuns( bitmap, row.Bounds );
        Assert.Equal( 2, keycaps.Count );
        Assert.All( keycaps, keycap => Assert.Equal( KeycapPainter.Height * Scale, KeycapHeight( bitmap, keycap, row.Bounds ) ) );
    }

    [Fact]
    public void TheCurrentToolCarriesACheckSoOnlyTheFocusedRowHasAPlate( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        var (bitmap, nodes) = RenderHelp( text );
        using var _ = bitmap;
        var current = Row( nodes, "Select tool" );
        var other = Row( nodes, "Text tool" );

        Assert.Equal( true, Assert.IsType<WidgetVisual>( current.Payload ).Checked );
        Assert.False( Assert.IsType<WidgetVisual>( current.Payload ).Focused );
        var probe = new SKPointI( ( int ) ((current.Bounds.Left + PlateProbe) * Scale), ( int ) (current.Bounds.Center.Y * Scale) );
        Assert.Equal( ChromePalette.Dark.Panel, bitmap.GetPixel( probe.X, probe.Y ) );
        Assert.True( CheckPixels( bitmap, current.Bounds ) > MinimumCheckPixels, $"{CheckPixels( bitmap, current.Bounds )} check pixels" );
        Assert.Equal( 0, CheckPixels( bitmap, other.Bounds ) );
    }

    [Fact]
    public void TheFocusRingOfAHelpRowStaysClearOfTheScrollBar( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        var (bitmap, nodes) = RenderHelp( text );
        using var _ = bitmap;
        var row = nodes.First( node => node.Key.Owner == TestNodeNames.HelpRow && node.Payload is WidgetVisual { Focused: true } );

        var top = ( int ) (row.Bounds.Top * Scale);
        var bottom = ( int ) (row.Bounds.Bottom * Scale);
        var left = ( int ) ((row.Bounds.Right - ScrollBarReach) * Scale);
        for ( var y = top; y < bottom; y++ )
        {
            for ( var x = left; x < row.Bounds.Right * Scale; x++ )
            {
                var pixel = bitmap.GetPixel( x, y );
                Assert.False( pixel.Blue > pixel.Red + AccentBlueMargin, $"The focus ring reaches the scroll bar at {x}, {y}." );
            }
        }
    }

    private static (SKBitmap Bitmap, DisplayNode[] Nodes) RenderHelp( SkiaTextLayoutEngine text )
    {
        using var composer = new FrameComposer( text );
        var app = new InteractionController( new AppConfig( ), new ManualTimeProvider( ), text, new( Width, Height ) );
        app.Execute( CommandNames.EnterSelectMode );
        app.Execute( CommandNames.ToggleHelp );
        var nodes = app.Build( );
        var bitmap = new SKBitmap( Width * Scale, Height * Scale, SKColorType.Rgba8888, SKAlphaType.Premul );
        composer.Render( bitmap, nodes, app.State.Viewport, Scale );

        return (bitmap, [.. nodes]);
    }

    private static DisplayNode Row( IEnumerable<DisplayNode> nodes, string label ) =>
        nodes.Single( node => node.Key.Owner == TestNodeNames.HelpRow && node.Payload is WidgetVisual visual && visual.Label == label );

    /// <summary>The runs of columns along a row where keycap fill shows both above and below the keys' letters.</summary>
    private static List<(int First, int Last)> KeycapRuns( SKBitmap bitmap, Rect2 row )
    {
        var runs = new List<(int First, int Last)>( );
        var above = ( int ) ((row.Center.Y - FillReach) * Scale);
        var below = ( int ) ((row.Center.Y + FillReach) * Scale);
        var start = -1;
        for ( var x = ( int ) (row.Left * Scale); x < ( int ) (row.Right * Scale); x++ )
        {
            var keycap = bitmap.GetPixel( x, above ) == ChromePalette.Dark.Badge && bitmap.GetPixel( x, below ) == ChromePalette.Dark.Badge;
            if ( keycap && start < 0 )
            {
                start = x;
            }

            if ( !keycap && start >= 0 )
            {
                runs.Add( (start, x - 1) );
                start = -1;
            }
        }

        return runs;
    }

    private static int CheckPixels( SKBitmap bitmap, Rect2 row )
    {
        var count = 0;
        for ( var y = ( int ) (row.Top * Scale); y < ( int ) (row.Bottom * Scale); y++ )
        {
            for ( var x = ( int ) (row.Left * Scale); x < ( int ) (row.Right * Scale); x++ )
            {
                count += IsCheckTint( bitmap.GetPixel( x, y ) ) ? 1 : 0;
            }
        }

        return count;
    }

    private static bool IsCheckTint( SKColor pixel ) => Math.Abs( pixel.Red - CheckTint.Red ) < TintTolerance &&
                                                       Math.Abs( pixel.Green - CheckTint.Green ) < TintTolerance &&
                                                       Math.Abs( pixel.Blue - CheckTint.Blue ) < TintTolerance;

    /// <summary>The tallest unbroken column of keycap fill in a keycap, which a column between its letters shows.</summary>
    private static int KeycapHeight( SKBitmap bitmap, (int First, int Last) keycap, Rect2 row )
    {
        var tallest = 0;
        for ( var x = keycap.First; x <= keycap.Last; x++ )
        {
            var height = 0;
            for ( var y = ( int ) (row.Top * Scale); y < ( int ) (row.Bottom * Scale); y++ )
            {
                height = bitmap.GetPixel( x, y ) == ChromePalette.Dark.Badge ? height + 1 : 0;
                tallest = Math.Max( tallest, height );
            }
        }

        return tallest;
    }
}
