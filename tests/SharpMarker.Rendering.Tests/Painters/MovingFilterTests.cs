using System.Collections.Immutable;
using System.Diagnostics;
using CsCheck;
using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Rendering.Painters;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>
/// Blur and pixelate redactions while something beneath them moves. They work at a reduced scale for as long as that lasts and at full scale from
/// the first frame after it, keep what they made while nothing they sample changes, and show what a composer that starts at that frame shows.
/// </summary>
[Collection( "Rendering frame budgets" )]
public sealed class MovingFilterTests
{
    private const int Iterations = 30;

    private const string DumpName = "moving-filter";

    private const int LargeWidth = 3840;

    private const int LargeHeight = 2160;

    private const int MeasuredDrags = 15;

    // Measured 0.6 to 0.7; 1 and more when both filter at full scale.
    private const double MostOfADrop = 0.85;

    // Measured 0.2 to 0.9; 2.0 to 3.1 with a nested filter reduced twice.
    private const double MostLevelsApart = 1.4;

    private static readonly Backdrop Board = Backdrop.Of( BoardLook.Solid( new( 250, 250, 245 ) ), new InheritBackground( ) );

    /// <summary>One frame: what is done, to which shapes, and how far it moves them.</summary>
    private readonly record struct Step( Act Act, int Shapes, int X, int Y );

    private enum Act
    {
        /// <summary>Shapes are dragged, or dragged further.</summary>
        Drag,

        /// <summary>Shapes are wiped by the eraser and not let go.</summary>
        Erase,

        /// <summary>What was dragged stays where it is.</summary>
        Drop,

        /// <summary>The drag or erasure ends without a change.</summary>
        Cancel,

        /// <summary>Smooth edges are turned on or off.</summary>
        Edges,

        /// <summary>Ink gets a halo or loses it, and shows in other colours.</summary>
        Colors
    }

    private static Gen<RedactedPiece[]> Pages => Gen
        .Select( Gen.Int[0, 8], Gen.Int[0, 300], Gen.Int[0, 200], Gen.Int[20, 160], Gen.Int[20, 120], Gen.Int[0, 11],
            ( kind, left, top, width, height, look ) => new RedactedPiece( kind, left, top, width, height, look ) )
        .Array[4, 24];

    private static Gen<Step[]> Steps => Gen
        .Select( Gen.Int[0, 12], Gen.Int[1, 1 << 24], Gen.Int[-250, 250], Gen.Int[-200, 200],
            ( act, shapes, x, y ) => new Step( act < 7 ? Act.Drag : ( Act ) (act - 7), shapes, x, y ) )
        .Array[4, 10];

    /// <summary>
    /// The scales keep a pixelated image at whole pixels. At another one, such as 1.25, Skia moves a block's edge by a pixel under another clip.
    /// Zoomed out, a blur samples further around itself on the page.
    /// </summary>
    [Theory]
    [InlineData( 1f, 1f )]
    [InlineData( 2f, 1f )]
    [InlineData( 1f, 0.5f )]
    [InlineData( 2f, 0.5f )]
    public void EveryFrameOfADragShowsWhatAFreshComposerShows( float scale, float zoom )
    {
        Gen
            .Select( Pages, Steps, Gen.Bool, Gen.Bool )
            .Sample( ( pieces, steps, live, halos ) => Exercise( pieces, steps, live, halos, scale, zoom ), iter: Iterations, threads: 1 );
    }

    private static void Exercise( RedactedPiece[] pieces, Step[] steps, bool live, bool halos, float scale, float zoom )
    {
        var page = RedactedStacks.Content( pieces, changed: false );
        var shapes = page.Shapes;
        var colors = halos ? page.Colors : InkColors.AsDrawn;
        var smooth = false;
        var view = new Viewport( new( RedactedPage.Width, RedactedPage.Height ) ) { Frozen = live ? new( RedactedPage.Picture, true ) : null, Zoom = zoom };
        var backdrop = live ? Backdrop.Live : Board;
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );

        FrameComposer Composer( ) => new( text, id => page.Asset( id ), new( PressureRasters: 0 ), antialiasing: ( ) => smooth, colors: ( ) => colors );

        var size = TargetPixelSize.For( view.Size, scale );
        using var composer = Composer( );
        using var target = new SKBitmap( size.Width, size.Height, SKColorType.Bgra8888, SKAlphaType.Premul );
        using var expected = new SKBitmap( target.Info );
        ShapePreviewVisual? preview = null;
        composer.Render( target, ComposerTests.Frame( shapes, backdrop: backdrop ), view, scale );
        foreach ( var step in steps )
        {
            (shapes, preview) = After( step, shapes, preview );
            smooth ^= step.Act == Act.Edges;
            if ( step.Act == Act.Colors )
            {
                colors = colors == page.Colors ? InkColors.AsDrawn : page.Colors;
            }

            var frame = ComposerTests.Frame( shapes, preview: preview, backdrop: backdrop );
            composer.Render( target, frame, view, scale );

            // Skia rounds a smooth edge differently where a partial repaint clips it, so smooth frames only stand between the compared ones.
            if ( smooth )
            {
                continue;
            }

            using var fresh = Composer( );
            fresh.Render( expected, frame, view, scale );
            FramePixels.AssertSame( expected, target, $"{step}", DumpName );
        }
    }

    private static (ImmutableArray<Shape> Shapes, ShapePreviewVisual? Preview) After( Step step, ImmutableArray<Shape> shapes, ShapePreviewVisual? preview )
    {
        switch ( step.Act )
        {
            case Act.Drag:
                return (shapes, new MoveVisual( Chosen( step, shapes ), new( step.X, step.Y ), null ));
            case Act.Erase:
                return (shapes, new EraseVisual( ImmutableStack.CreateRange( Chosen( step, shapes ) ) ));
            case Act.Drop when preview is MoveVisual move:
                return ([.. shapes.Select( shape => move.Targets.Contains( shape.Id ) ? Moved( shape, move.Offset ) : shape )], null);
            case Act.Edges or Act.Colors:
                return (shapes, preview);
            default:
                return (shapes, null);
        }
    }

    private static HashSet<ShapeId> Chosen( Step step, ImmutableArray<Shape> shapes ) =>
    [
        .. shapes
            .Where( ( _, index ) => (step.Shapes >> index % 24 & 1) == 1 )
            .Select( shape => shape.Id )
    ];

    private static Shape Moved( Shape shape, Vector2 by ) => shape with { Placement = shape.Placement with { Origin = shape.Placement.Origin + by } };

    /// <summary>
    /// A drag beneath a filter reduces its sample, also once the shape has left it, as the shape's own place is uncovered. A drag beneath nothing
    /// that it samples does not, and neither does one of a shape above it.
    /// </summary>
    [Theory]
    [InlineData( RedactionMode.Blur )]
    [InlineData( RedactionMode.Pixelate )]
    public void OnlyADragOfWhatAFilterSamplesReducesIt( RedactionMode mode )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var painter = new ShapePainter( text );
        var beneath = RedactedShapes.Box( new( 90, 90 ), new( 20, 20 ), RedactedStacks.Secret );
        var beside = RedactedShapes.Box( new( 330, 230 ), new( 20, 20 ), RedactedStacks.Secret );
        var above = RedactedShapes.Box( new( 90, 90 ), new( 20, 20 ), RedactedStacks.Secret );
        ImmutableArray<Shape> shapes = [beneath, beside, RedactionPaintingTests.Shape( mode ), above];

        bool IsReducedBy( Shape shape, Vector2 by )
        {
            var drag = new MoveVisual( new HashSet<ShapeId> { shape.Id }, by, null );

            return painter.IsFilterReduced( Document( shapes, drag ), 2, 1 );
        }

        Assert.True( IsReducedBy( beneath, new( 5, 0 ) ) );
        Assert.True( IsReducedBy( beneath, new( 250, 150 ) ) );
        Assert.True( IsReducedBy( beside, new( -240, -140 ) ) );
        Assert.False( IsReducedBy( beside, new( -5, 0 ) ) );
        Assert.False( IsReducedBy( above, new( 5, 0 ) ) );
        Assert.False( painter.IsFilterReduced( Document( shapes, null ), 2, 1 ) );
    }

    private static DocumentVisual Document( ImmutableArray<Shape> shapes, ShapePreviewVisual? preview ) => ComposerTests
        .Frame( shapes, preview: preview )
        .Select( node => node.Payload )
        .OfType<DocumentVisual>( )
        .Single( );

    /// <summary>A shape let go far from a filter that sampled its old place leaves the filter at full scale in that very frame.</summary>
    [Theory]
    [InlineData( RedactionMode.Blur )]
    [InlineData( RedactionMode.Pixelate )]
    public void TheFrameThatEndsADragHasTheFilterAtFullScale( RedactionMode mode )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var target = ComposerTests.Target( );
        var view = new Viewport( new( 400, 300 ) );
        var beneath = RedactedShapes.Box( new( 90, 90 ), new( 20, 20 ), RedactedStacks.Secret );
        ImmutableArray<Shape> shapes = [beneath, RedactionPaintingTests.Shape( mode )];
        composer.Render( target, ComposerTests.Frame( shapes ), view );
        foreach ( var x in ( int[] ) [240, 250] )
        {
            var drag = new MoveVisual( new HashSet<ShapeId> { beneath.Id }, new( x, 150 ), null );
            composer.Render( target, ComposerTests.Frame( shapes, preview: drag ), view );
        }

        shapes = shapes.SetItem( 0, Moved( beneath, new( 250, 150 ) ) );
        composer.Render( target, ComposerTests.Frame( shapes ), view );

        using var fresh = new FrameComposer( text );
        using var expected = ComposerTests.Target( );
        fresh.Render( expected, ComposerTests.Frame( shapes ), view );
        FramePixels.AssertSame( expected, target, "after the drag", DumpName );
    }

    /// <summary>
    /// The lower blur spreads the moving box into the part of itself that the upper blur samples, although the box never comes near that part.
    /// </summary>
    [Fact]
    public void ADragBeneathOneFilterReachesTheFilterAboveThatSamplesIt( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var target = ComposerTests.Target( );
        var view = new Viewport( new( 400, 300 ) );
        var box = RedactedShapes.Box( new( 50, 100 ), new( 40, 80 ), RedactedStacks.Secret );
        var lower = RedactionPaintingTests.Shape( RedactionMode.Blur ) with
        {
            Placement = new( new( 100, 80 ), 0 ),
            Area = new( RedactionAreaKind.Rectangle, new( 100, 120 ) ),
            Strength = 50
        };

        var upper = lower with
        {
            Id = ShapeId.New( ),
            Placement = new( new( 130, 90 ), 0 ),
            Area = new( RedactionAreaKind.Rectangle, new( 200, 100 ) ),
            Strength = 1
        };

        ImmutableArray<Shape> shapes = [box, lower, upper];
        composer.Render( target, ComposerTests.Frame( shapes ), view );

        var drag = ComposerTests.Frame( shapes, preview: new MoveVisual( new HashSet<ShapeId> { box.Id }, new( 0, -90 ), null ) );
        composer.Render( target, drag, view );

        using var fresh = new FrameComposer( text );
        using var expected = ComposerTests.Target( );
        fresh.Render( expected, drag, view );
        FramePixels.AssertSame( expected, target, "during the drag", DumpName );
    }

    /// <summary>
    /// A lower blur is worked out with what the Secure redactions above it hide filled in, so dragging one away changes the lower blur, and with it
    /// the filter above that samples it, although the redaction is nowhere near what that filter samples.
    /// </summary>
    [Fact]
    public void ADragOfARedactionReachesAFilterThatSamplesABlurBeneathIt( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var target = ComposerTests.Target( );
        var view = new Viewport( new( 400, 300 ) );
        var box = RedactedShapes.Box( new( 110, 100 ), new( 50, 80 ), RedactedStacks.Secret );
        var lower = Filter( RedactionMode.Blur, new( 100, 80 ), new( 100, 120 ) ) with { Strength = 50 };
        var secure = Filter( RedactionMode.Secure, new( 105, 95 ), new( 60, 90 ) );
        var upper = Filter( RedactionMode.Pixelate, new( 170, 90 ), new( 80, 100 ) );
        ImmutableArray<Shape> shapes = [box, lower, secure, upper];
        composer.Render( target, ComposerTests.Frame( shapes ), view );

        var drag = ComposerTests.Frame( shapes, preview: new MoveVisual( new HashSet<ShapeId> { secure.Id }, new( -100, 110 ), null ) );
        composer.Render( target, drag, view );

        using var fresh = new FrameComposer( text );
        using var expected = ComposerTests.Target( );
        fresh.Render( expected, drag, view );
        FramePixels.AssertSame( expected, target, "during the drag", DumpName );
    }

    /// <summary>
    /// A drag that has not moved yet shows the page as it was, so its reduced filters look like the full ones, also one filter in another's sample.
    /// </summary>
    [Theory]
    [InlineData( RedactionMode.Blur, RedactionMode.Blur )]
    [InlineData( RedactionMode.Blur, RedactionMode.Pixelate )]
    [InlineData( RedactionMode.Pixelate, RedactionMode.Blur )]
    [InlineData( RedactionMode.Pixelate, RedactionMode.Pixelate )]
    public void AReducedFilterLooksLikeTheFullOne( RedactionMode lower, RedactionMode upper )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var full = ComposerTests.Target( );
        using var reduced = ComposerTests.Target( );
        var view = new Viewport( new( 400, 300 ) );
        var box = RedactedShapes.Box( new( 60, 60 ), new( 120, 90 ), RedactedStacks.Secret );
        ImmutableArray<Shape> shapes =
        [
            box, Filter( lower, new( 40, 40 ), new( 200, 160 ) ), Filter( upper, new( 100, 80 ), new( 220, 160 ) )
        ];

        using var composer = new FrameComposer( text );
        composer.Render( full, ComposerTests.Frame( shapes ), view );
        using var dragging = new FrameComposer( text );
        dragging.Render( reduced, ComposerTests.Frame( shapes, preview: new MoveVisual( new HashSet<ShapeId> { box.Id }, default, null ) ), view );

        var difference = full.Bytes
            .Zip( reduced.Bytes, ( first, second ) => Math.Abs( first - second ) )
            .Average( );

        Assert.InRange( difference, double.Epsilon, MostLevelsApart );
    }

    private static RedactionShape Filter( RedactionMode mode, Point2 at, Size2 size ) => RedactionPaintingTests.Shape( mode ) with
    {
        Id = ShapeId.New( ),
        Placement = new( at, 0 ),
        Area = new( RedactionAreaKind.Rectangle, size )
    };

    /// <summary>
    /// A pixel of a reduced sample covers several of the screen's, so one on the edge of a Secure redaction must not mix in what lies just inside
    /// that edge, whether the redaction is above the filter or below it.
    /// </summary>
    [Theory]
    [InlineData( RedactionMode.Blur, false )]
    [InlineData( RedactionMode.Blur, true )]
    [InlineData( RedactionMode.Pixelate, false )]
    [InlineData( RedactionMode.Pixelate, true )]
    public void AReducedFilterShowsNothingFromJustInsideASecureEdge( RedactionMode mode, bool secureAbove )
    {
        Assert.Equal( WhileDragging( mode, secureAbove, RedactedStacks.Secret ), WhileDragging( mode, secureAbove, RedactedStacks.ChangedSecret ) );
    }

    private static byte[] WhileDragging( RedactionMode mode, bool secureAbove, Rgba secret )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var target = ComposerTests.Target( );
        var moving = RedactedShapes.Box( new( 90, 90 ), new( 20, 20 ), RedactedShapes.Dark );
        var hidden = RedactedShapes.Box( new( 125, 85 ), new( 20, 40 ), secret );
        var secure = RedactionPaintingTests.Shape( RedactionMode.Secure ) with
        {
            Placement = new( new( 121, 81 ), 0 ),
            Area = new( RedactionAreaKind.Rectangle, new( 28, 48 ) )
        };
        var filter = RedactionPaintingTests.Shape( mode ) with { Id = new( new( 1, 0, 0, new byte[8] ) ) };
        ImmutableArray<Shape> shapes = secureAbove ? [moving, hidden, filter, secure] : [moving, hidden, secure, filter];
        var drag = new MoveVisual( new HashSet<ShapeId> { moving.Id }, new( 4, 3 ), null );

        composer.Render( target, ComposerTests.Frame( shapes, preview: drag ), new( new( 400, 300 ) ) );

        return target.Bytes;
    }

    /// <summary>The budget is of bytes, not of filters: a page with many small ones filters each once, however often it is repainted.</summary>
    [Fact]
    public void ManySmallFiltersAreAllKept( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var target = ComposerTests.Target( );
        ImmutableArray<Shape> shapes = [.. Enumerable.Range( 0, 20 ).Select( Small )];

        composer.Render( target, ComposerTests.Frame( shapes ), new( new( 400, 300 ) ) );

        Assert.Equal( shapes.Length, composer.RedactionUsage.Entries );
    }

    private static RedactionShape Small( int place ) => RedactionPaintingTests.Shape( RedactionMode.Blur ) with
    {
        Id = ShapeId.New( ),
        Placement = new( new( place % 5 * 80, place / 5 * 70 ), 0 ),
        Area = new( RedactionAreaKind.Rectangle, new( 60, 50 ) )
    };

    /// <summary>
    /// A frame of a drag beneath a blur over most of a 4K output takes less time than the frame that drops the shape, which repaints the same
    /// shapes and filters at full scale, as every frame of the drag once did.
    /// </summary>
    [Fact]
    [Trait( "Category", "Performance" )]
    public void ADragBeneathALargeBlurFiltersFewPixels( )
    {
        FrameBudget.AssertFits( MeasureDrags );
    }

    private static FrameBudgetRound MeasureDrags( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var target = new SKBitmap( LargeWidth, LargeHeight, SKColorType.Bgra8888, SKAlphaType.Premul );
        var view = new Viewport( new( LargeWidth, LargeHeight ) );
        var blur = RedactionPaintingTests.Shape( RedactionMode.Blur ) with
        {
            Placement = new( new( LargeWidth * 0.1f, LargeHeight * 0.1f ), 0 ),
            Area = new( RedactionAreaKind.Rectangle, new( LargeWidth * 0.8f, LargeHeight * 0.8f ) )
        };

        ImmutableArray<Shape> shapes = [RedactedShapes.Box( new( LargeWidth / 2, LargeHeight / 2 ), new( 60, 40 ), RedactedShapes.Dark ), blur];
        var drags = new List<double>( );
        var drops = new List<double>( );

        double Time( ShapePreviewVisual? preview )
        {
            var started = Stopwatch.GetTimestamp( );
            composer.Render( target, ComposerTests.Frame( shapes, preview: preview ), view );

            return Stopwatch.GetElapsedTime( started ).TotalMilliseconds;
        }

        Time( null );
        for ( var index = 0; index < MeasuredDrags; index++ )
        {
            var by = new Vector2( 10, 5 );
            drags.Add( Time( new MoveVisual( new HashSet<ShapeId> { shapes[0].Id }, by, null ) ) );
            shapes = shapes.SetItem( 0, Moved( shapes[0], by ) );
            drops.Add( Time( null ) );
        }

        var ratio = Median( drags ) / Median( drops );

        return new( ratio < MostOfADrop, $"a drag frame {Median( drags ):F1} ms, a drop {Median( drops ):F1} ms, ratio {ratio:F2}, budget < {MostOfADrop}" );
    }

    private static double Median( List<double> times ) => times
        .Order( )
        .ElementAt( times.Count / 2 );
}
