using SharpMarker.Domain;
using SharpMarker.Rendering.Painters;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

public sealed partial class PaperPaintingTests
{
    [Theory]
    [MemberData( nameof( Goldens ) )]
    public void EachPaperHasStablePixels( string kind, int scale )
    {
        var paper = Enum.Parse<PaperKind>( kind.Replace( "-", "" ), ignoreCase: true );
        using var pixels = Render( Board( paper, spacing: 32 ), scale: scale );

        GoldenTests.Compare( "paper-" + kind + "-" + scale + ".png", pixels );
    }

    /// <summary>At spacing 40, the lines, dots and crossings of each paper are where its pattern puts them, and the board shows between.</summary>
    [Theory]
    [InlineData( PaperKind.Grid, 40, 20, 20, 20 )]
    [InlineData( PaperKind.Grid, 20, 40, 20, 20 )]
    [InlineData( PaperKind.Lines, 20, 40, 40, 20 )]
    [InlineData( PaperKind.Dots, 40, 40, 40, 20 )]
    [InlineData( PaperKind.IsometricLines, 35, 40, 17, 20 )]
    [InlineData( PaperKind.IsometricLines, 100, 58, 17, 20 )]
    [InlineData( PaperKind.IsometricDots, 35, 20, 17, 10 )]
    public void EachPaperMarksItsPatternAndLeavesTheBoardBetween( PaperKind kind, int x, int y, int clearX, int clearY )
    {
        using var pixels = Render( Board( kind ) );

        Assert.True( Darkest( pixels, x, y ) < 240, $"{kind} must mark {x},{y}" );
        Assert.Equal( new SKColor( 250, 250, 250 ), pixels.GetPixel( clearX, clearY ) );
    }

    [Fact]
    public void PaperOnADarkBoardIsLightAndOnALightBoardIsDark( )
    {
        using var dark = Render( Board( PaperKind.Grid, Black ) );
        using var light = Render( Board( PaperKind.Grid ) );

        // A line on a pixel edge shares its ink between the pixels either side.
        Assert.True( Lightest( dark, 40, 20 ) > 25 );
        Assert.True( Darkest( light, 40, 20 ) < 240 );
    }

    /// <summary>
    /// A grid line at a board x lands where the view puts that x, at output scales 1, 1.5 and 2 and zooms, with the board moved by a fraction
    /// below zero; half a cell on, the board shows.
    /// </summary>
    [Theory]
    [InlineData( 1f, 1f )]
    [InlineData( 1.5f, 1f )]
    [InlineData( 2f, 1f )]
    [InlineData( 1f, 2f )]
    [InlineData( 1.5f, 2.5f )]
    [InlineData( 2f, 1.75f )]
    public void PaperStaysOnTheBoardAtEveryScaleAndZoom( float scale, float zoom )
    {
        var viewport = new Viewport( new( 400, 300 ) ) { Offset = new( -37.3f, -53.6f ) }.ZoomAt( zoom, new( 130, 90 ) );
        using var pixels = Render( Board( PaperKind.Grid ), viewport, scale );

        // Board y 100 is halfway between two of the grid's rows.
        var cell = 40f * zoom * scale;
        var row = (100 * zoom + viewport.Origin.Y) * scale;
        var found = 0;
        foreach ( var line in new[] { 0, 40, 80 } )
        {
            var x = (line * zoom + viewport.Origin.X) * scale;
            if ( x < 2 || x + cell / 2 > pixels.Width - 2 || row < 2 || row > pixels.Height - 2 )
            {
                continue;
            }

            Assert.True( Darkest( pixels, ( int ) MathF.Floor( x ), ( int ) row ) < 240, $"The line at board x {line} must be at device x {x}" );
            Assert.Equal( new SKColor( 250, 250, 250 ), pixels.GetPixel( ( int ) (x + cell / 2), ( int ) row ) );
            found++;
        }

        Assert.True( found > 0 );
    }

    /// <summary>
    /// Dense paper over a large view is repeated from a tile, and its lines still fall where the view puts them, within the half pixel that
    /// placing the tile on whole pixels allows, at fractional scales and zooms with the board moved below zero.
    /// </summary>
    [Theory]
    [InlineData( 1f, 1f )]
    [InlineData( 1.5f, 1f )]
    [InlineData( 2f, 1.75f )]
    [InlineData( 1.25f, 2.5f )]
    public void DensePaperIsRepeatedWhereItsLinesBelong( float scale, float zoom )
    {
        var viewport = new Viewport( new( 1200, 900 ) ) { Offset = new( -1000.3f, -2000.6f ) }.ZoomAt( zoom, new( 130, 90 ) );
        using var pixels = Render( Board( PaperKind.Grid, spacing: 8 ), viewport, scale );

        // The view's top left on the board, and a board y halfway between two of the grid's rows.
        var left = -viewport.Origin.X / zoom;
        var top = -viewport.Origin.Y / zoom;
        var row = (MathF.Floor( (top + 60 / zoom) / 8 ) * 8 + 4) * zoom + viewport.Origin.Y;

        for ( var line = MathF.Ceiling( left / 8 ) * 8; line < left + 1200 / zoom; line += 8 )
        {
            var x = (line * zoom + viewport.Origin.X) * scale;
            if ( x < 2 || x > pixels.Width - 4 * zoom * scale - 2 )
            {
                continue;
            }

            Assert.True( Darkest( pixels, ( int ) MathF.Round( x ), ( int ) (row * scale) ) < 240, $"The line at board x {line} must be near device x {x}" );
            Assert.Equal( new SKColor( 250, 250, 250 ), pixels.GetPixel( ( int ) MathF.Round( x + 4 * zoom * scale ), ( int ) (row * scale) ) );
        }
    }

    /// <summary>
    /// Repainting part of a board, as a stroke's damage does, paints what painting all of it does, across the bands a repeated tile is
    /// placed by, with the board moved near the farthest it goes either way.
    /// </summary>
    [Theory]
    [InlineData( PaperKind.IsometricDots, 1.25f, 53.6f, 1_000_000f )]
    [InlineData( PaperKind.IsometricLines, 1.5f, -999_999.3f, -12.7f )]
    [InlineData( PaperKind.Grid, 2f, 0.4f, -0.4f )]
    [InlineData( PaperKind.Dots, 1f, 400_000.5f, 3f )]
    public void RepaintingPartOfABoardPaintsWhatPaintingAllOfItDoes( PaperKind kind, float scale, float boardX, float boardY )
    {
        var board = Board( kind, spacing: 8 );
        using var whole = Painted( board, scale, boardX, boardY, null );
        using var parts = new SKBitmap( whole.Info );
        foreach ( var part in new[]
                 {
                     new SKRectI( 0, 0, 1300, 700 ), new SKRectI( 1300, 0, 2600, 700 ), new SKRectI( 0, 700, 1300, 1400 ),
                     new SKRectI( 1300, 700, 2600, 1400 ), new SKRectI( 1020, 300, 1040, 1100 )
                 } )
        {
            using var piece = Painted( board, scale, boardX, boardY, part );
            using var canvas = new SKCanvas( parts );
            canvas.ClipRect( SKRect.Create( part.Left, part.Top, part.Width, part.Height ) );
            using var image = SKImage.FromBitmap( piece );
            canvas.DrawImage( image, 0, 0, new SKSamplingOptions( SKFilterMode.Nearest ) );
        }

        Assert.True( whole
            .Bytes.AsSpan( )
            .SequenceEqual( parts.Bytes ), "A repainted part must match the whole board" );
    }

    /// <summary>A board moved by whole pixels shows its paper moved by them, as the screen moves what it already shows.</summary>
    [Theory]
    [InlineData( PaperKind.IsometricDots, 1.25f )]
    [InlineData( PaperKind.IsometricLines, 1f )]
    [InlineData( PaperKind.Dots, 1.5f )]
    public void MovingTheBoardByWholePixelsMovesItsPaperByThem( PaperKind kind, float scale )
    {
        var board = Board( kind, spacing: 8 );
        using var before = Painted( board, scale, -731.3f, 22.9f, null );
        using var after = Painted( board, scale, -731.3f + 1037 / scale, 22.9f + 611 / scale, null );

        for ( var y = 0; y < 700; y += 7 )
        {
            for ( var x = 0; x < 1500; x += 3 )
            {
                Assert.Equal( before.GetPixel( x + 1037, y + 611 ), after.GetPixel( x, y ) );
            }
        }
    }

    /// <summary>
    /// The screen moves what it already shows by whole pixels as the board is moved, settled or while it is held, and paints only what comes
    /// into view: the paper there must join what was moved with no seam, so a grid whose period is whole pixels repeats exactly across the
    /// frame, with the board moved by half pixels and nearly as far as it goes.
    /// </summary>
    [Theory]
    [InlineData( 1.25f, 1f, 8, 838_861.25f, 4f, false )]
    [InlineData( 1.25f, 1f, 8, 838_861.25f, 4f, true )]
    [InlineData( 1f, 1f, 8, -0.5f, 1f, false )]
    [InlineData( 1f, 1f, 8, 0.5f, -1f, true )]
    [InlineData( 2f, 1f, 8, -999_000.25f, 3.5f, false )]
    [InlineData( 2f, 1f, 8, -999_000.25f, 3.5f, true )]
    [InlineData( 1.5f, 1f, 8, 0.1f, 0.6f, true )]
    [InlineData( 3f, 8f, 8, 999_000f, 1.5f, true )]
    [InlineData( 1.25f, 2f, 200, 419_430.625f, 404f, false )]
    public void AMovedBoardsPaperJoinsWhatWasMoved( float scale, float zoom, int spacing, float offset, float move, bool held )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        var frame = ComposerTests.Frame( [], backdrop: Board( PaperKind.Grid, spacing: spacing ) );
        var size = new Size2( spacing > 100 ? 800 : 400, 300 );
        var viewport = new Viewport( size ).ZoomAt( zoom, new( 0, 0 ) ) with { Offset = new( offset, offset / 3 ) };
        using var pixels = new SKBitmap( ( int ) MathF.Round( size.Width * scale ), ( int ) MathF.Round( size.Height * scale ), SKColorType.Bgra8888,
            SKAlphaType.Premul );

        var period = ( int ) (spacing * zoom * scale);
        composer.Render( pixels, frame, viewport, scale );

        for ( var step = 0; step < 6; step++ )
        {
            viewport = viewport.MoveBoard( new( move, move / 2 ) );
            composer.Render( pixels, frame, viewport, scale, transientView: held );

            AssertPeriodic( pixels, period, pixels.Width, pixels.Height );
        }
    }

    /// <summary>
    /// A picture page that takes the board's colour shows the board's paper around the picture, here out of view; repainted in full, as after
    /// a colour profile changes, and then moved, the paper still joins with no seam.
    /// </summary>
    [Fact]
    public void PaperBesideAPictureJoinsAfterAFullRepaintAndAMove( )
    {
        var png = ScenePngBuilder.Image( 40, 30, PngColor.Rgba, ( _, _ ) => SKColors.Green );
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text, _ => png );
        var look = BoardLook.Solid( White ) with { Paper = new( PaperKind.Grid, 8 ) };
        var picture = new ImageBackground( new( new string( 'b', 64 ) ) ) { Frame = new( 1000, 1000, 1040, 1030 ) };
        var frame = ComposerTests.Frame( [], backdrop: Backdrop.Of( look, picture ) );
        var viewport = new Viewport( new( 400, 300 ) ) { Offset = new( 300.33334f, 0 ) };
        using var pixels = new SKBitmap( 600, 450, SKColorType.Bgra8888, SKAlphaType.Premul );
        composer.Render( pixels, frame, viewport, 1.5f );
        viewport = viewport.MoveBoard( new( 296, 0 ) );
        composer.Render( pixels, frame, viewport, 1.5f );

        composer.Render( pixels, frame, viewport, 1.5f, forceFull: true );
        viewport = viewport.MoveBoard( new( 4, 0 ) );
        composer.Render( pixels, frame, viewport, 1.5f );

        AssertPeriodic( pixels, 12, pixels.Width, pixels.Height );
    }

    /// <summary>
    /// Given where the board's origin lies, as the screen gives it for pixels it keeps, paper is placed from it, whether drawn line by line or
    /// repeated, however far the canvas's own translation is off it.
    /// </summary>
    [Theory]
    [InlineData( 200, 2.5f, -1_048_071.5, -3_000.25, -1_048_071.5625f, -3_000f,
        -1_048_071.25f, -3_000.5f )]
    [InlineData( 8, 2.5f, -1_048_071.5, -3_000.25, -1_048_071.5625f, -3_000f,
        -1_048_071.25f, -3_000.5f )]
    [InlineData( 200, 1.5f, 0, 0, 0f, 0f,
        -5f, 0f )]
    public void PaperIsPlacedFromTheOriginItIsGiven( int spacing, float scale, double originX, double originY, float firstX, float firstY, float secondX,
        float secondY )
    {
        var board = Board( PaperKind.Grid, spacing: spacing );

        SKBitmap Paint( float translateX, float translateY )
        {
            var pixels = new SKBitmap( 1000, 600, SKColorType.Bgra8888, SKAlphaType.Premul );
            using var canvas = new SKCanvas( pixels );
            canvas.Translate( translateX, translateY );
            canvas.Scale( scale );
            BoardPainter.Paint( canvas, board, origin: (originX, originY) );

            return pixels;
        }

        using var first = Paint( firstX, firstY );
        using var second = Paint( secondX, secondY );

        Assert.Contains( first.Pixels, pixel => pixel.Red < 240 );
        Assert.True( first
            .Bytes.AsSpan( )
            .SequenceEqual( second.Bytes ), "Paper must be placed from the origin given" );
    }

    /// <summary>
    /// A long held pan far from the board's origin rebuilds the view a little off at every step; once it settles, the board is placed afresh
    /// from the view, as a fresh frame places it.
    /// </summary>
    [Fact]
    public void ALongHeldPanSettlesWhereAFreshFrameWould( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        var frame = ComposerTests.Frame( [ComposerTests.Box( 100, 100 )], backdrop: Board( PaperKind.Grid, spacing: 8 ) );
        var viewport = new Viewport( new( 400, 300 ) ).ZoomAt( 8, new( 0, 0 ) ) with { Offset = new( 999_000, 0 ) };
        using var held = new FrameComposer( text );
        using var heldPixels = new SKBitmap( 1200, 900, SKColorType.Bgra8888, SKAlphaType.Premul );
        held.Render( heldPixels, frame, viewport, 3 );
        for ( var step = 0; step < 391; step++ )
        {
            viewport = viewport.MoveBoard( new( 1.5f, 0 ) );
            held.Render( heldPixels, frame, viewport, 3, transientView: true );
        }

        held.Render( heldPixels, frame, viewport, 3 );
        using var fresh = new FrameComposer( text );
        using var freshPixels = new SKBitmap( heldPixels.Info );
        fresh.Render( freshPixels, frame, viewport, 3 );

        Assert.True( heldPixels
            .Bytes.AsSpan( )
            .SequenceEqual( freshPixels.Bytes ), "A settled pan must show the board as a fresh frame does" );
    }

    /// <summary>A held pan at a fractional output scale paints only the strips that come into view, frame after frame.</summary>
    [Fact]
    public void AHeldPanAtAFractionalScalePaintsOnlyWhatComesIntoView( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        var frame = ComposerTests.Frame( [ComposerTests.Box( 100, 100 )], backdrop: Board( PaperKind.Grid, spacing: 8 ) );
        var viewport = new Viewport( new( 400, 300 ) ) { Offset = new( 0.1f, 0.1f ) };
        using var pixels = new SKBitmap( 600, 450, SKColorType.Bgra8888, SKAlphaType.Premul );
        composer.Render( pixels, frame, viewport, 1.5f );

        for ( var step = 0; step < 12; step++ )
        {
            viewport = viewport.MoveBoard( new( 0.6f, 0 ) );
            var result = composer.Render( pixels, frame, viewport, 1.5f, transientView: true );

            Assert.False( result.DocumentRepainted, $"Frame {step} must not paint the whole document" );
            Assert.InRange( result.ExposureRegions.Sum( region => region.Width * region.Height ), 0, 600 * 450 / 8 );
        }
    }

    /// <summary>Dense paper on a quarter-turned canvas, as under a turned redaction, is drawn dot by dot.</summary>
    [Fact]
    public void DensePaperOnATurnedCanvasIsDrawn( )
    {
        using var pixels = new SKBitmap( 1200, 800, SKColorType.Rgba8888, SKAlphaType.Premul );
        using var canvas = new SKCanvas( pixels );
        canvas.Translate( 1200, 0 );
        canvas.RotateDegrees( 90 );

        BoardPainter.Paint( canvas, Board( PaperKind.IsometricDots, spacing: 8 ) );

        Assert.Contains( pixels.Pixels, pixel => pixel.Red < 250 );
    }

    /// <summary>Paper given an area, as under a picture, stays inside it, though its dots on the edge reach beyond.</summary>
    [Fact]
    public void PaperStaysInsideTheAreaItIsGiven( )
    {
        using var pixels = new SKBitmap( 200, 200, SKColorType.Rgba8888, SKAlphaType.Premul );
        using var canvas = new SKCanvas( pixels );

        BoardPainter.Paint( canvas, Board( PaperKind.Dots ), new SKRect( 40, 40, 120, 120 ) );

        Assert.Equal( 0, pixels.GetPixel( 39, 80 )
            .Alpha );

        Assert.Equal( 0, pixels.GetPixel( 80, 39 )
            .Alpha );

        Assert.True( pixels.GetPixel( 40, 80 )
                         .Red <
                     250 );
    }

    /// <summary>Repeated from a tile, dense paper looks as it does drawn line by line and dot by dot, block for block.</summary>
    [Theory]
    [InlineData( PaperKind.IsometricDots )]
    [InlineData( PaperKind.IsometricLines )]
    [InlineData( PaperKind.Dots )]
    public void RepeatedPaperLooksAsDrawnPaperDoes( PaperKind kind )
    {
        using var drawn = Painted( Board( kind, spacing: 8 ), 1.25f, -37.3f, 911.6f, null, repeat: false );
        using var repeated = Painted( Board( kind, spacing: 8 ), 1.25f, -37.3f, 911.6f, null );

        // Blocks wide enough that the pixel or so the tile may be placed off by moves little ink across their edges.
        for ( var top = 0; top < 1376; top += 32 )
        {
            for ( var left = 0; left < 2592; left += 32 )
            {
                Assert.InRange( Mean( drawn, left, top ) - Mean( repeated, left, top ), -3, 3 );
            }
        }
    }

    /// <summary>A picture that takes the board's colour shows the board's paper beside it; one with an underlay of its own does not.</summary>
    [Fact]
    public void PaperShowsUnderAPictureOnlyWhereItTakesTheBoardsColour( )
    {
        var look = BoardLook.Solid( White ) with { Paper = new( PaperKind.Grid, 40 ) };
        var picture = new ImageBackground( new( new string( 'b', 64 ) ) ) { Frame = new( 200, 150, 400, 300 ) };
        var image = ScenePngBuilder.Image( 40, 30, PngColor.Rgba, ( _, _ ) => SKColors.Green );

        using var inherited = Render( Backdrop.Of( look, picture ), assets: image );
        using var own = Render( Backdrop.Of( look, picture with { Underlay = White } ), assets: image );

        Assert.True( Darkest( inherited, 40, 20 ) < 240 );
        Assert.Equal( new SKColor( 250, 250, 250 ), own.GetPixel( 40, 20 ) );
        Assert.Equal( SKColors.Green, inherited.GetPixel( 300, 250 ) );
    }
}
