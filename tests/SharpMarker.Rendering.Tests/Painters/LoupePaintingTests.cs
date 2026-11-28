using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Rendering.Painters;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>
/// Wayscriber's pixel loupe, which the region picker and the eyedropper share: eleven pixels a side around the pointer, each an eight-pixel
/// cell, the middle one ringed white and black, with a swatch and the hex code of its colour below. It magnifies what the overlay shows under
/// its chrome, the board or frozen desktop and the drawings, and nothing over the live desktop.
/// </summary>
public sealed class LoupePaintingTests
{
    private static readonly SKColor Board = new( 250, 250, 250 );

    private static readonly SKColor Red = new( 200, 20, 80 );

    /// <summary>The middle of the pixel at (240, 145), deep inside the red box.</summary>
    private static readonly Point2 InsideTheBox = new( 240.5f, 145.5f );

    private static readonly Rect2 LoupePanel = new( 258, 164, 358, 288 );

    [Theory]
    [InlineData( 1 )]
    [InlineData( 2 )]
    public void TheLoupeMagnifiesTheBoardAndDrawingsAcrossAnEdgeWithStablePixels( int scale )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var target = ComposerTests.Target( scale );
        var node = Node( new( 208.5f, 145.5f ), new( 226, 164, 326, 288 ) );
        composer.Render( target, Frame( [ComposerTests.Box( 210, 125 )], node ), new( new( 400, 300 ) ), scale );

        // At either scale the leftmost column of cells is the board left of the box's stroke, and the middle column is on that stroke.
        Assert.Equal( Board, Cell( target, node, 0, 5, scale ) );
        Assert.Equal( Red, Cell( target, node, 5, 5, scale ) );
        Assert.Equal( Red, Cell( target, node, 10, 0, scale ) );
        Assert.Equal( Red, target.GetPixel( ( int ) ((node.Bounds.Left + 13) * scale), ( int ) ((node.Bounds.Bottom - 18) * scale) ) );
        GoldenTests.Compare( "loupe-" + scale + ".png", target );
    }

    [Fact]
    public void TheMiddleCellIsRingedAndTheHexCodeIsWrittenBesideItsSwatch( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var target = ComposerTests.Target( );
        var node = Node( InsideTheBox, LoupePanel );
        composer.Render( target, Frame( [ComposerTests.Box( 210, 125 )], node ), new( new( 400, 300 ) ) );

        var middle = 5 * LoupeVisual.Cell + LoupeVisual.Padding;
        Assert.Equal( SKColors.White, target.GetPixel( ( int ) (node.Bounds.Left + middle), ( int ) (node.Bounds.Top + middle + 4) ) );
        Assert.Equal( Red, Cell( target, node, 5, 5, 1 ) );
        Assert.True( Light( target, new( node.Bounds.Left + 30, node.Bounds.Bottom - 22, node.Bounds.Right - 4, node.Bounds.Bottom - 4 ) ) > 20,
            "The hex code is not written beside the swatch." );
    }

    /// <summary>A drawing changed under the pointer repaints the loupe beside it, though its own damage does not reach the panel.</summary>
    [Fact]
    public void ADrawingChangedUnderThePointerRepaintsTheLoupe( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var otherText = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var reference = new FrameComposer( otherText );
        using var target = ComposerTests.Target( );
        using var expected = ComposerTests.Target( );
        var viewport = new Viewport( new( 400, 300 ) );
        var node = Node( new( 268.5f, 163.5f ), new( 286, 22, 386, 146 ) );
        var box = ComposerTests.Box( 210, 125 );
        composer.Render( target, Frame( [box], node ), viewport );

        var green = new Rgba( 20, 150, 70 );
        var frame = Frame( [box with { Style = box.Style with { Fill = green, Stroke = green } }], node );
        var result = composer.Render( target, frame, viewport );
        reference.Render( expected, frame, viewport, forceFull: true );

        Assert.Equal( expected.Bytes, target.Bytes );
        Assert.True( result.Regions.Sum( region => region.Width * region.Height ) < target.Width * target.Height );
    }

    /// <summary>
    /// The loupe shows the canvas colours as they are displayed, after a colour profile maps them, and names the same colour as the eyedropper
    /// picks: here red is mapped to blue, and blue to green, so blue that a profile shows must not be mapped again. A profile that maps only
    /// the chrome leaves the canvas red, and the cells and swatch, which show the canvas, stay red too, though the loupe's own chrome is mapped.
    /// </summary>
    [Theory]
    [InlineData( true, false )]
    [InlineData( true, true )]
    [InlineData( false, true )]
    public void TheLoupeShowsAndNamesTheCanvasColoursAsAProfileDisplaysThem( bool canvas, bool ui )
    {
        var shown = canvas ? new Rgba( 0, 0, 255 ) : new Rgba( 255, 0, 0 );
        using var mapped = Render( InkColors.Custom( Ocean( ), StrokeHalo.Off, canvas, ui ), new( 255, 0, 0 ) );
        using var plain = Render( InkColors.AsDrawn, shown );

        var node = Node( InsideTheBox, LoupePanel );
        var canvasPixel = mapped.GetPixel( 240, 145 );
        Assert.Equal( canvas ? SKColors.Blue : SKColors.Red, canvasPixel );
        Assert.Equal( canvasPixel, Cell( mapped, node, 5, 5, 1 ) );
        Assert.Equal( canvasPixel, Cell( mapped, node, 0, 0, 1 ) );
        Assert.Equal( canvasPixel, mapped.GetPixel( ( int ) node.Bounds.Left + 13, ( int ) node.Bounds.Bottom - 18 ) );

        // The hex code is the plain loupe's over that displayed colour.
        Assert.Equal( Pixels( plain, HexCode( node ) ), Pixels( mapped, HexCode( node ) ) );
    }

    /// <summary>
    /// Reading the canvas or the composed screen, mapped through a profile or not, painting the loupe again over the same colour allocates
    /// nothing.
    /// </summary>
    [Theory]
    [InlineData( false, false, false )]
    [InlineData( true, false, false )]
    [InlineData( false, true, false )]
    [InlineData( true, true, false )]
    [InlineData( false, false, true )]
    [InlineData( true, false, true )]
    [InlineData( false, true, true )]
    [InlineData( true, true, true )]
    public void RepaintingTheLoupeAllocatesNoManagedObjectsAfterWarmup( bool profiled, bool screen, bool light )
    {
        var colors = profiled ? InkColors.Custom( Profile( "#C81450", "#00FF00" ), StrokeHalo.Off, true, true ) : InkColors.AsDrawn;
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var target = ComposerTests.Target( );
        using var canvas = new SKCanvas( target );
        target.Erase( Red );
        using var source = SKImage.FromBitmap( target );
        using var loupe = new PixelLoupe( text ) { Light = light };
        var visual = new LoupeVisual( InsideTheBox );
        for ( var index = 0; index < 10; index++ )
        {
            Paint( loupe, canvas, screen ? target : null, source, visual, colors );
        }

        var bytes = AllocationMeasurement.Minimum( ( ) =>
        {
            for ( var index = 0; index < 30; index++ )
            {
                Paint( loupe, canvas, screen ? target : null, source, visual, colors );
            }
        } );

        Assert.Equal( 0, bytes );
    }

    /// <summary>Red shown as blue and blue as green, so a colour mapped twice would show green.</summary>
    private static RenderColorProfile Ocean( ) => new( new( )
    {
        Id = "ocean",
        Name = "Ocean",
        Mappings = [new( ) { From = "#FF0000", To = "#0000FF" }, new( ) { From = "#0000FF", To = "#00FF00" }]
    } );

    private static RenderColorProfile Profile( string from, string to ) =>
        new( new( ) { Id = "probe", Name = "Probe", Mappings = [new( ) { From = from, To = to }] } );

    /// <summary>A board with the red box drawn in <paramref name="box"/> and the loupe over its middle, in <paramref name="colors"/>.</summary>
    private static SKBitmap Render( InkColors colors, Rgba box )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text, colors: ( ) => colors );
        var target = ComposerTests.Target( );
        composer.Render( target, Frame( [ComposerTests.Box( 210, 125, box )], Node( InsideTheBox, LoupePanel ) ), new( new( 400, 300 ) ) );

        return target;
    }

    /// <summary>Where the hex code is written: right of the swatch, inside the panel's border.</summary>
    private static Rect2 HexCode( DisplayNode node ) =>
        new( node.Bounds.Left + 27, node.Bounds.Bottom - LoupeVisual.LabelHeight - 2, node.Bounds.Right - 2, node.Bounds.Bottom - 2 );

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

    /// <summary>Paints the loupe in <see cref="LoupePanel"/> from the composed <paramref name="screen"/> if given, else from the canvas.</summary>
    private static void Paint( PixelLoupe loupe, SKCanvas canvas, SKBitmap? screen, SKImage canvasPixels, LoupeVisual visual, InkColors colors )
    {
        if ( screen is not null )
        {
            loupe.PaintScreen( canvas, screen, LoupePanel, visual, 1, colors );
        }
        else
        {
            loupe.PaintCanvas( canvas, canvasPixels, LoupePanel, visual, 1, SKMatrix.Identity, colors );
        }
    }

    private static DisplayNode Node( Point2 pointer, Rect2 panel ) =>
        new( new( NodeLayer.Overlay, "region-picker:loupe", 0 ), panel, NodeSpace.Screen, new LoupeVisual( pointer ) );

    private static ImmutableArray<DisplayNode> Frame( ImmutableArray<Shape> shapes, DisplayNode loupe, Backdrop? backdrop = null ) =>
        ComposerTests.Frame( shapes, loupe, backdrop: backdrop );

    /// <summary>The colour in the middle of the loupe's cell in <paramref name="column"/> and <paramref name="row"/>, clear of the rings.</summary>
    private static SKColor Cell( SKBitmap target, DisplayNode node, int column, int row, int scale )
    {
        var x = node.Bounds.Left + LoupeVisual.Padding + (column + 0.5f) * LoupeVisual.Cell;
        var y = node.Bounds.Top + LoupeVisual.Padding + (row + 0.5f) * LoupeVisual.Cell;

        return target.GetPixel( ( int ) (x * scale), ( int ) (y * scale) );
    }

    private static int Light( SKBitmap target, Rect2 area )
    {
        var count = 0;
        for ( var y = ( int ) area.Top; y < ( int ) area.Bottom; y++ )
        {
            for ( var x = ( int ) area.Left; x < ( int ) area.Right; x++ )
            {
                if ( target.GetPixel( x, y ) is { Red: > 200, Green: > 200, Blue: > 200 } )
                {
                    count++;
                }
            }
        }

        return count;
    }
}
