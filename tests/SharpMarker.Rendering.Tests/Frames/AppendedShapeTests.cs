using System.Collections.Immutable;
using System.Diagnostics;
using CsCheck;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>
/// Shapes added on top of a page, as at every lift of the pen, among the other changes a page sees. A shape that is only added is painted
/// onto the kept pixels, whatever it crosses, and the frame must have the pixels that a new composer paints in full.
/// </summary>
[Collection( "Rendering frame budgets" )]
public sealed class AppendedShapeTests
{
    private const int Iterations = 60;

    private const string DumpName = "appended";

    private const string InkNode = "ink";

    /// <summary>The operations that only add a shape come first, so that a run of them alone can be generated.</summary>
    private const int LastAppend = 6;

    /// <summary>
    /// Leaves out the first two operations, translucent strokes. Repainted under a clip, their layers are rounded another way by a level,
    /// whatever changed, and the comparison is exact.
    /// </summary>
    private const int FirstMixed = 2;

    private const int LastOperation = 17;

    private const int DenseStrokes = 1500;

    private const int MeasuredFrames = 9;

    /// <summary>
    /// How much of the time of a full repaint a lift of the pen over a dense page may take. Both are timed in the same round, so a busy machine
    /// slows both.
    /// </summary>
    private const double MostOfFullRepaint = 0.5;

    /// <summary>The operation that moves the shape its X picks, and adds a stroke.</summary>
    private const int MoveAndAppend = 16;

    private static readonly byte[] Png = RedactedPage.Png( Beneath.Original );

    /// <summary>One change of the page: what it does, and where.</summary>
    private readonly record struct Step( int Operation, int X, int Y );

    [Theory]
    [InlineData( 1f )]
    [InlineData( 1.5f )]
    public void ShapesAddedOnTopMatchFullPaintingWithSmoothEdges( float scale ) =>
        Steps( 0, LastAppend ).Sample( steps => Exercise( Page( ), steps, scale, antialiasing: true ), iter: Iterations );

    /// <summary>
    /// Antialiasing is off here, as a repaint under a clip smooths edges a little differently. The fill and the clip of a redaction, and the
    /// border of one that hides content, are smoothed all the same.
    /// </summary>
    [Theory]
    [InlineData( 1f )]
    [InlineData( 1.5f )]
    public void ShapesAddedAmongOtherChangesMatchFullPainting( float scale ) =>
        Steps( FirstMixed, LastOperation ).Sample( steps => Exercise( Page( ), steps, scale, antialiasing: false ), iter: Iterations );

    /// <summary>
    /// The repaint for the added stroke reaches only the last column of the blur. Its border was once smoothed with antialiasing off, and Skia
    /// rounds a smoothed border another way under so narrow a clip.
    /// </summary>
    [Fact]
    public void AStrokeWhoseRepaintCutsOneColumnOffABlurMatchesFullPainting( )
    {
        ImmutableArray<Shape> shapes = [Redaction( RedactionMode.Blur, new( 0, 90, 60 ) ), Stroke( new( 0, 254, 182 ) )];

        // With two shapes on the page, the odd X picks the stroke to move.
        Step[] steps = [new( MoveAndAppend, 165, 105 )];

        Exercise( shapes, steps, 1.5f, antialiasing: false );
    }

    private static Gen<Step[]> Steps( int first, int last ) => Gen
        .Select( Gen.Int[first, last], Gen.Int[0, 340], Gen.Int[0, 240], ( operation, x, y ) => new Step( operation, x, y ) )
        .Array[4, 14];

    /// <summary>The page that the generated steps start from.</summary>
    private static ImmutableArray<Shape> Page( ) =>
        [Stroke( new( 3, 60, 40 ) ), Redaction( RedactionMode.Blur, new( 0, 90, 60 ) ), Pressure( new( 0, 30, 90 ) )];

    private static void Exercise( ImmutableArray<Shape> shapes, Step[] steps, float scale, bool antialiasing )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var partial = Composer( text, antialiasing );
        using var actual = new SKBitmap( ( int ) (RedactedPage.Width * scale), ( int ) (RedactedPage.Height * scale) );
        using var expected = new SKBitmap( actual.Info );
        var view = new Viewport( new( RedactedPage.Width, RedactedPage.Height ) ) { Frozen = new( RedactedPage.Picture, true ) };
        partial.Render( actual, ComposerTests.Frame( shapes, backdrop: Backdrop.Live ), view, scale );
        foreach ( var step in steps )
        {
            (shapes, view) = Apply( shapes, view, step );
            var frame = Frame( shapes, step );

            partial.Render( actual, frame, view, scale );
            RenderFresh( expected, frame, view, scale, antialiasing );

            FramePixels.AssertSame( expected, actual, $"Partial/full mismatch after {step}", DumpName );
        }
    }

    private static FrameComposer Composer( SkiaTextLayoutEngine text, bool antialiasing ) =>
        new( text, _ => Png, colors: ( ) => RedactedPage.Halos, antialiasing: ( ) => antialiasing );

    private static void RenderFresh( SKBitmap target, ImmutableArray<DisplayNode> frame, Viewport view, float scale, bool antialiasing )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = Composer( text, antialiasing );
        composer.Render( target, frame, view, scale, forceFull: true );
    }

    private static (ImmutableArray<Shape> Shapes, Viewport View) Apply( ImmutableArray<Shape> shapes, Viewport view, Step step ) => step.Operation switch
    {
        0 => (shapes.Add( Translucent( Stroke( step ) ) ), view),
        1 => (shapes.Add( Translucent( Pressure( step ) ) ), view),
        2 => (shapes.Add( Stroke( step ) with { Kind = StrokeKind.Highlighter } ), view),
        3 => (shapes.Add( Pressure( step ) ), view),
        4 => (shapes.Add( RedactedShapes.Text( new( step.X, step.Y ), "Added on top", RedactedShapes.Dark ) ), view),
        5 => (shapes.Add( RedactedShapes.Image( new( step.X, step.Y ), new( 40, 30 ) ) ), view),
        6 => (shapes.Add( Stroke( step ) ).Add( RedactedShapes.Box( new( step.Y, step.X / 2f ), new( 60, 40 ), RedactedShapes.Light ) ), view),
        7 => (shapes.Add( Redaction( RedactionMode.Secure, step ) ), view),
        8 => (shapes.Add( Redaction( RedactionMode.Blur, step ) ).Add( Stroke( step ) ), view),
        9 => (shapes.Add( Redaction( RedactionMode.Pixelate, step ) ), view),
        10 => (shapes.RemoveAt( step.X % shapes.Length ).Add( Stroke( step ) ), view),
        11 => (shapes.RemoveAt( shapes.Length - 1 ).Add( Pressure( step ) ).Add( Stroke( step ) ), view),
        12 => (shapes.Insert( step.X % shapes.Length, Stroke( step ) ), view),
        13 => (shapes.Add( Stroke( step ) ), view with { Pan = new( step.X / 20, step.Y / 20 ) }),
        MoveAndAppend => (shapes.SetItem( step.X % shapes.Length, Moved( shapes[step.X % shapes.Length] ) ).Add( Stroke( step ) ), view),
        _ => (shapes.Add( Stroke( step ) ), view)
    };

    /// <summary>The page, for the last operations with a drag, an erase or a redaction being drawn, which then ends as the next step adds shapes.</summary>
    private static ImmutableArray<DisplayNode> Frame( ImmutableArray<Shape> shapes, Step step )
    {
        var frame = ComposerTests.Frame( shapes, preview: Preview( shapes, step ), backdrop: Backdrop.Live );
        if ( step.Operation != LastOperation )
        {
            return frame;
        }

        var document = ( DocumentVisual ) frame[1].Payload;

        return frame.SetItem( 1, frame[1] with { Payload = document with { Draft = Redaction( RedactionMode.Secure, step ) } } );
    }

    private static ShapePreviewVisual? Preview( ImmutableArray<Shape> shapes, Step step )
    {
        var target = shapes[step.Y % shapes.Length].Id;

        return step.Operation switch
        {
            14 => new MoveVisual( new HashSet<ShapeId> { target }, new( step.X / 10, step.Y / 10 ), null ),
            15 => new EraseVisual( ImmutableStack<ShapeId>.Empty.Push( target ) ),
            _ => null
        };
    }

    private static StrokeShape Stroke( Step at ) => RedactedShapes.Stroke( new( at.X, at.Y ), new( RedactedPage.Width - at.X, at.Y + 40 ),
        at.X % 2 == 0 ? RedactedShapes.Dark : RedactedShapes.Light );

    private static StrokeShape Pressure( Step at ) => Stroke( at ) with { Pressure = [0.4f, 1, 0.6f] };

    private static Shape Translucent( Shape shape ) => shape with { Style = shape.Style with { Opacity = 0.5f } };

    private static Shape Moved( Shape shape ) => shape with { Placement = shape.Placement with { Origin = shape.Placement.Origin + new Vector2( 9, 5 ) } };

    private static RedactionShape Redaction( RedactionMode mode, Step at ) => new( )
    {
        Id = ShapeId.New( ),
        Placement = new( new( at.X, at.Y ), 0 ),
        Style = RedactedShapes.Box( new( 0, 0 ), new( 1, 1 ), RedactedShapes.Dark ).Style,
        Area = new( RedactionAreaKind.Rectangle, new( 70, 50 ) ),
        Mode = mode
    };

    [Fact]
    public void AStrokeAcrossADensePageRepaintsOnlyItsOwnPlace( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var target = ComposerTests.Target( );
        var view = new Viewport( new( 400, 300 ) );
        var shapes = Dense( 100, 400, 300 );
        composer.Render( target, ComposerTests.Frame( shapes ), view );

        var added = composer.Render( target, ComposerTests.Frame( shapes.Add( Short( 200, 150 ) ) ), view );

        // The strokes touch one another across the whole page, which repainting all that the new one crosses would reach.
        var region = Assert.Single( added.DocumentRegions );
        Assert.InRange( region.Width * region.Height, 1, 2500 );
        Assert.Equal( added.DocumentRegions, added.Regions );
    }

    [Fact]
    [Trait( "Category", "Performance" )]
    public void ALiftOfThePenOverADensePageCostsAFractionOfAFullRepaint( ) => FrameBudget.AssertFits( MeasureDensePage );

    private static FrameBudgetRound MeasureDensePage( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var target = new SKBitmap( 3840, 2160, SKColorType.Bgra8888, SKAlphaType.Premul );
        var view = new Viewport( new( 1920, 1080 ) );
        var shapes = Dense( DenseStrokes, 1920, 1080 );
        composer.Render( target, ComposerTests.Frame( shapes ), view, 2 );

        var full = new List<double>( );
        var lift = new List<double>( );
        for ( var index = 0; index < MeasuredFrames; index++ )
        {
            full.Add( Time( composer, target, shapes, view, forceFull: true ) );
            shapes = shapes.Add( Short( 200 + index * 100, 500 ) );
            lift.Add( Time( composer, target, shapes, view, forceFull: false ) );
        }

        full.Sort( );
        lift.Sort( );
        var (whole, one) = (full[MeasuredFrames / 2], lift[MeasuredFrames / 2]);

        return new( one < whole * MostOfFullRepaint, $"{DenseStrokes} strokes: a lift={one:F2} ms, a full repaint={whole:F2} ms" );
    }

    private static double Time( FrameComposer composer, SKBitmap target, ImmutableArray<Shape> shapes, Viewport view, bool forceFull )
    {
        var frame = ComposerTests.Frame( shapes );
        var started = Stopwatch.GetTimestamp( );
        composer.Render( target, frame, view, 2, forceFull );

        return Stopwatch.GetElapsedTime( started ).TotalMilliseconds;
    }

    /// <summary>Strokes in rows across an output, each touching the next in its row and in the row below.</summary>
    private static ImmutableArray<Shape> Dense( int count, int width, int height )
    {
        var columns = ( int ) MathF.Ceiling( MathF.Sqrt( count * width / ( float ) height ) );
        var rows = ( int ) MathF.Ceiling( count / ( float ) columns );
        var (across, down) = (width / ( float ) columns, height / ( float ) rows);

        return
        [
            .. Enumerable
                .Range( 0, count )
                .Select( index => ( Shape ) RedactedShapes.Stroke( new( index % columns * across, index / columns * down ),
                    new( (index % columns + 1) * across, (index / columns + 1) * down ), RedactedShapes.Dark ) )
        ];
    }

    private static StrokeShape Short( float x, float y ) => RedactedShapes.Stroke( new( x, y ), new( x + 20, y ), RedactedShapes.Light );
}
