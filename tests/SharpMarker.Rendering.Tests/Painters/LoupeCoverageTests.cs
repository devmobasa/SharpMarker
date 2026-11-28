using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>
/// The eyedropper's click takes the overlay's own pixel only where that pixel is opaque; elsewhere it reads the desktop showing through. The
/// loupe follows the same rule: it shows where the overlay's pixel under the pointer is opaque, whatever the backdrop, and is left out where
/// the desktop shows through, as on a page whose picture has a transparent underlay. Of its cells, those the desktop shows through keep the
/// panel's colour.
/// </summary>
public sealed class LoupeCoverageTests
{
    private static readonly AssetId Picture = new( new string( 'a', 64 ) );

    private static readonly AssetId Desktop = new( new string( 'd', 64 ) );

    private static readonly SKColor PictureRed = new( 220, 30, 40 );

    /// <summary>A 200 by 150 picture, opaque but for a half-transparent strip ten pixels wide down its left edge.</summary>
    private static readonly byte[] PicturePng = ScenePngBuilder.Image( 200, 150, PngColor.Rgba, ( x, _ ) => PictureRed.WithAlpha( PictureAlpha( x ) ) );

    private static readonly byte[] DesktopPng = ScenePngBuilder.Image( 400, 300, PngColor.Rgba, ( x, y ) => new( ( byte ) x, ( byte ) y, 90 ) );

    /// <summary>The picture's place on the page, one pixel of it to one of the output.</summary>
    private static readonly Rect2 PictureFrame = new( 100, 75, 300, 225 );

    [Theory]
    [InlineData( "picture-page", 200.5f, 150.5f, true )]
    [InlineData( "picture-page", 50.5f, 50.5f, false )]
    [InlineData( "board", 50.5f, 50.5f, true )]
    [InlineData( "frozen", 50.5f, 50.5f, true )]
    [InlineData( "live", 50.5f, 50.5f, false )]
    [InlineData( "live", 240.5f, 145.5f, true )]
    public void TheLoupeShowsOnlyWhereTheOverlaysPixelUnderThePointerIsOpaque( string backdrop, float x, float y, bool shown )
    {
        var node = Node( new( x, y ) );
        using var withLoupe = Render( backdrop, node );
        using var without = Render( backdrop, null );

        Assert.Equal( shown, !Pixels( withLoupe, node.Bounds ).SequenceEqual( Pixels( without, node.Bounds ) ) );
        if ( shown )
        {
            Assert.Equal( without.GetPixel( ( int ) x, ( int ) y ), Cell( withLoupe, node, 5, 5 ) );
        }
    }

    /// <summary>By the picture's half-transparent edge the cells over it show the panel, not a blend with a desktop the loupe cannot see.</summary>
    [Fact]
    public void CellsTheDesktopShowsThroughKeepThePanelsColour( )
    {
        var node = Node( new( 112.5f, 150.5f ) );
        using var target = Render( "picture-page", node );
        var panel = target.GetPixel( ( int ) node.Bounds.Left + 3, ( int ) node.Bounds.Top + 50 );

        Assert.Equal( panel, Cell( target, node, 0, 5 ) );
        Assert.Equal( panel, Cell( target, node, 2, 5 ) );
        Assert.Equal( PictureRed, Cell( target, node, 5, 5 ) );
    }

    private static byte PictureAlpha( int x ) => x < 10 ? ( byte ) 128 : byte.MaxValue;

    /// <summary>The loupe's node as the eyedropper places it: 18 pixels below and right of the pointer, on whole pixels.</summary>
    private static DisplayNode Node( Point2 pointer )
    {
        var left = MathF.Round( pointer.X + 18 );
        var top = MathF.Round( pointer.Y + 18 );

        return new( new( NodeLayer.Overlay, "eyedropper:loupe", 0 ), new( left, top, left + 100, top + 124 ), NodeSpace.Screen,
            new LoupeVisual( pointer, LoupeSource.Screen ) );
    }

    private static SKBitmap Render( string backdrop, DisplayNode? loupe )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text, asset => asset == Desktop ? DesktopPng : PicturePng );
        var target = ComposerTests.Target( );
        var shapes = backdrop == "live" ? ImmutableArray.Create<Shape>( ComposerTests.Box( 210, 125 ) ) : [];
        var viewport = new Viewport( new( 400, 300 ) ) { Frozen = backdrop == "frozen" ? new( Desktop, true ) : null };
        composer.Render( target, ComposerTests.Frame( shapes, loupe, backdrop: BackdropOf( backdrop ) ), viewport );

        return target;
    }

    private static Backdrop BackdropOf( string name ) => name switch
    {
        "picture-page" => new( null, new ImageBackground( Picture ) { Frame = PictureFrame } ),
        "board" => new( new Rgba( 250, 250, 250 ), null ),
        _ => Backdrop.Live
    };

    /// <summary>The colour in the middle of the loupe's cell in <paramref name="column"/> and <paramref name="row"/>, clear of the rings.</summary>
    private static SKColor Cell( SKBitmap target, DisplayNode node, int column, int row ) => target.GetPixel(
        ( int ) (node.Bounds.Left + LoupeVisual.Padding + (column + 0.5f) * LoupeVisual.Cell),
        ( int ) (node.Bounds.Top + LoupeVisual.Padding + (row + 0.5f) * LoupeVisual.Cell) );

    private static SKColor[] Pixels( SKBitmap target, Rect2 area )
    {
        var pixels = new List<SKColor>( );
        for ( var y = ( int ) area.Top; y < ( int ) area.Bottom; y++ )
        {
            for ( var x = ( int ) area.Left; x < ( int ) area.Right; x++ )
            {
                pixels.Add( target.GetPixel( x, y ) );
            }
        }

        return [.. pixels];
    }
}
