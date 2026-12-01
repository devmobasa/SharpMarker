using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>
/// A blur across the seam between two monitors frozen into tiles samples both monitors' pixels: near the seam each monitor's half matches
/// the same blur over one continuous desktop, rather than blurring only its own side into nothing past its edge.
/// </summary>
public sealed class RedactionSeamTests
{
    private static readonly AssetId Left = new( new string( 'a', 64 ) );

    private static readonly AssetId Right = new( new string( 'b', 64 ) );

    private static readonly AssetId Whole = new( new string( 'c', 64 ) );

    /// <summary>Where the seam runs, between the left monitor, black, and the right one, white.</summary>
    private const int Seam = 200;

    /// <summary>How close to the seam the blur is compared, on the left monitor's side.</summary>
    private const int NearSeam = Seam - 2;

    private const int Row = 150;

    /// <summary>A column on the left monitor that the blur does not reach.</summary>
    private const int FarFromTheBlur = 20;

    /// <summary>The most a channel may differ from the continuous desktop's blur, for rounding between the two renders.</summary>
    private const int Tolerance = 4;

    [Fact]
    public void ABlurAcrossTwoFrozenMonitorsMatchesOneContinuousDesktopNearTheSeam( )
    {
        var desktop = ScenePngBuilder.Image( 2 * Seam, 300, PngColor.Rgb, ( x, _ ) => x < Seam ? SKColors.Black : SKColors.White );
        var monitor = LeftMonitor( );
        var continuous = new Viewport( new( 2 * Seam, 300 ) ) { Frozen = new FrozenBackground( Whole, true ) };

        using var split = Paint( monitor, TileAssets( ) );
        using var one = Paint( continuous, id => id == Whole ? desktop : null );

        var near = split.GetPixel( NearSeam, Row );
        var expected = one.GetPixel( NearSeam, Row );
        Assert.True( expected.Red > 40, $"The continuous blur near the seam mixes in the white side: {expected}" );
        Assert.InRange( near.Red - expected.Red, -Tolerance, Tolerance );
        Assert.InRange( near.Green - expected.Green, -Tolerance, Tolerance );
        Assert.InRange( near.Blue - expected.Blue, -Tolerance, Tolerance );
    }

    /// <summary>
    /// The neighbour's tile that a blur across the seam paints must not take the place of this monitor's own frozen desktop: after an edit
    /// and a full repaint, the desktop away from the blur still shows its frozen pixels, not the grey placeholder of a missing image.
    /// </summary>
    [Fact]
    public void ABlurAcrossTheSeamKeepsThisMonitorsFrozenDesktopAfterAnEditAndAFullRepaint( )
    {
        var blur = SeamBlur( );
        var mark = ComposerTests.Box( FarFromTheBlur, FarFromTheBlur );
        var edited = ComposerTests.Frame( [blur, mark], backdrop: Backdrop.Live );
        var monitor = LeftMonitor( );
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text, TileAssets( ) );
        using var pixels = new SKBitmap( Seam, 300, SKColorType.Rgba8888, SKAlphaType.Premul );

        composer.Render( pixels, ComposerTests.Frame( [blur], backdrop: Backdrop.Live ), monitor );
        composer.Render( pixels, edited, monitor );
        composer.Render( pixels, edited, monitor, forceFull: true );

        Assert.Equal( SKColors.Black, pixels.GetPixel( FarFromTheBlur, Row ) );
    }

    /// <summary>The left monitor's view of a freeze of both monitors.</summary>
    private static Viewport LeftMonitor( )
    {
        ImmutableArray<FrozenTile> tiles =
        [
            new( "DP-1", Left, true, new( 0, 0, Seam, 300 ) ),
            new( "DP-2", Right, true, new( Seam, 0, 2 * Seam, 300 ) )
        ];

        return new Viewport( new( Seam, 300 ) ) { Frozen = new FrozenBackground( Left, true ) { Tiles = tiles } };
    }

    /// <summary>The two monitors' frozen pixels: the left one black, the right one white.</summary>
    private static Func<AssetId, ReadOnlyMemory<byte>?> TileAssets( )
    {
        var black = ScenePngBuilder.Image( Seam, 300, PngColor.Rgb, ( _, _ ) => SKColors.Black );
        var white = ScenePngBuilder.Image( Seam, 300, PngColor.Rgb, ( _, _ ) => SKColors.White );

        var tiles = new Dictionary<AssetId, ReadOnlyMemory<byte>> { [Left] = black, [Right] = white };

        return id => tiles.TryGetValue( id, out var png ) ? png : null;
    }

    /// <summary>A blur from well inside the left monitor to well inside the right one.</summary>
    private static RedactionShape SeamBlur( ) => new( )
    {
        Id = ShapeId.New( ),
        Placement = new( new( Seam - 60, Row - 40 ), 0 ),
        Style = Session
            .Create( )
            .Tools.StyleFor( Tool.Pen ),
        Area = new( RedactionAreaKind.Rectangle, new( 120, 80 ) ),
        Mode = RedactionMode.Blur,
        Strength = 12
    };

    /// <summary>The live desktop's frame with the seam blur.</summary>
    private static SKBitmap Paint( Viewport viewport, Func<AssetId, ReadOnlyMemory<byte>?> assets )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text, assets );
        var pixels = new SKBitmap( ( int ) viewport.Size.Width, ( int ) viewport.Size.Height, SKColorType.Rgba8888, SKAlphaType.Premul );
        composer.Render( pixels, ComposerTests.Frame( [SeamBlur( )], backdrop: Backdrop.Live ), viewport );

        return pixels;
    }
}
