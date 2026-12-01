using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>The Shapes fly-out with each tool's icon, and the replay bar with its Copy button, pixel for pixel.</summary>
[Trait( "Category", "Linux" )]
public sealed class ShapesAndCopyGoldenTests
{
    private const int Width = 1280;

    private const int Height = 800;

    private const int ReviewMargin = 12;

    private static readonly AppConfig Still = new( ) { Ui = new( ) { ReducedMotion = ReducedMotion.On } };

    [Theory]
    [InlineData( 1 )]
    [InlineData( 2 )]
    public void TheShapesFlyOutShowsEachToolsIcon( int scale )
    {
        var s = Scenario.Start( Still, size: new( Width, Height ) );
        var shapes = Node( s, "toolbar:shapes" ).Bounds;

        s.Press( shapes.Right - 6, shapes.Bottom - 6 ).Release( );

        using var image = Crop( s, Node( s, "toolbar-popup:panel" ).Bounds, scale );
        GoldenTests.Compare( "shapes-fly-out-" + scale + ".png", image );
    }

    [Fact]
    public void TheReplayBarCarriesItsCopyButton( )
    {
        var s = Scenario.Start( Still, size: new( Width, Height ) );
        for ( var index = 0; index < 4; index++ )
        {
            s.Press( 200, 160 + index * 40 ).Move( 900, 180 + index * 40 ).Release( );
        }

        s.Command( CommandNames.ExportReplayMp4 );

        using var image = Crop( s, Node( s, "replay-bar:panel" ).Bounds, 1 );
        GoldenTests.Compare( "replay-bar-copy-1.png", image );
    }

    private static DisplayNode Node( Scenario s, string owner ) => s
        .App.Build( )
        .Single( node => node.Key.Owner == owner );

    /// <summary>The frame at <paramref name="scale"/>, cut to <paramref name="bounds"/> and a margin to review it by.</summary>
    private static SKBitmap Crop( Scenario s, Rect2 bounds, int scale )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var frame = new SKBitmap( Width * scale, Height * scale, SKColorType.Rgba8888, SKAlphaType.Premul );
        composer.Render( frame, s.App.Build( ), s.App.State.Viewport, scale );

        var area = bounds.Inflate( ReviewMargin );
        var crop = new SKRectI( Math.Max( 0, ( int ) (area.Left * scale) ), Math.Max( 0, ( int ) (area.Top * scale) ),
            Math.Min( frame.Width, ( int ) (area.Right * scale) ), Math.Min( frame.Height, ( int ) (area.Bottom * scale) ) );

        using var subset = new SKBitmap( );
        Assert.True( frame.ExtractSubset( subset, crop ) );

        return subset.Copy( );
    }
}
