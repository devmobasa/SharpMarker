using System.Collections.Immutable;
using CsCheck;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>
/// Shape Pen ink being drawn is painted into a live raster, and points appended to it repaint only the part of it that the index of its
/// 32-point blocks finds under the newest segments. Generated runs of growth, fewer points, a moved end, another stroke and a shape moving
/// beneath the ink must paint what a fresh composer paints for the whole frame.
/// </summary>
public sealed class LiveInkDamageTests
{
    private const int BlockSize = 32;

    private const int MostPoints = 150;

    private const string DumpName = "live-ink";

    private const string InkNodeName = "ink";

    /// <summary>
    /// Single edge pixels that Skia rounds the other way when the same ink is painted under another clip. Over about 25,000 generated frames
    /// no frame had more than 2; ink missing from a repaint, or left behind by one, changes hundreds.
    /// </summary>
    private const int StrayPixels = 4;

    /// <summary>
    /// Edges without antialiasing. Skia antialiases the curved edges of ink appended under a clip a little differently from ink painted
    /// at once, which is not what these runs look for.
    /// </summary>
    private static readonly Func<bool> Aliased = ( ) => false;

    private enum Change
    {
        Grows, FewerPoints, EndMoves, AnotherStroke, BeneathMoves
    }

    /// <summary>One change to the drawing, with an amount from 1 to 40 that sets how far it goes.</summary>
    private readonly record struct Step( Change Change, int Amount );

    [Theory]
    [InlineData( 1f )]
    [InlineData( 1.25f )]
    [InlineData( 2f )]
    public void GeneratedInkChangesPaintAsAFreshComposerPaintsThem( float scale )
    {
        Gen
            .Select( Gen.Enum<Change>( ), Gen.Int[1, 40], ( change, amount ) => new Step( change, amount ) )
            .Array[4, 24]
            .Sample( steps => Exercise( steps, scale ), iter: 40 );
    }

    private static void Exercise( Step[] steps, float scale )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text, antialiasing: Aliased );
        using var actual = new SKBitmap( ( int ) (400 * scale), ( int ) (300 * scale), SKColorType.Rgba8888, SKAlphaType.Premul );
        using var expected = new SKBitmap( actual.Info );
        var viewport = new Viewport( new( 400, 300 ) );
        var drawing = new Drawing( );

        composer.Render( actual, drawing.Frame( ), viewport, scale );

        foreach ( var step in steps )
        {
            drawing.Apply( step );
            var frame = drawing.Frame( );
            composer.Render( actual, frame, viewport, scale );
            RenderFresh( expected, frame, viewport, scale );

            FramePixels.AssertSame( expected, actual, $"Live ink at scale {scale} after {step}", DumpName, StrayPixels );
        }
    }

    /// <summary>The frame as a new composer paints it in full, sharing no live raster or index with the composer under test.</summary>
    private static void RenderFresh( SKBitmap target, ImmutableArray<DisplayNode> frame, Viewport viewport, float scale )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text, antialiasing: Aliased );
        composer.Render( target, frame, viewport, scale, forceFull: true );
    }

    /// <summary>
    /// The ink being drawn and the shape beneath it, which each step changes. Like the stroke session, it shares the ink's sealed blocks from
    /// frame to frame and keeps the ink's node while the ink is unchanged.
    /// </summary>
    private sealed class Drawing
    {
        private static readonly Rgba Board = new( 236, 240, 232 );

        private ImmutableArray<Point2> _points = [.. Enumerable.Range( 0, MostPoints ).Select( Wave )];

        private int _count = 2;

        private InkBlock? _blocks;

        private DisplayNode? _ink;

        private StrokeShape _prototype = PressurePaintingTests.Stroke( ) with
        {
            Placement = new( new( 20, 150 ), 0 ),
            Points = [],
            Pressure = null
        };

        private RectangleShape _beneath = ComposerTests.Box( 60, 120 );

        internal Drawing( )
        {
            _prototype = _prototype with { Style = _prototype.Style with { Width = 12 } };
        }

        internal void Apply( Step step )
        {
            switch ( step.Change )
            {
                case Change.Grows:
                    _count = Math.Min( _count + step.Amount, MostPoints );
                    _ink = null;

                    break;
                case Change.FewerPoints:
                    _count = Math.Max( 1, _count - step.Amount );
                    _blocks = null;
                    _ink = null;

                    break;
                case Change.EndMoves:
                    // The last point is never sealed in a block, so the blocks stay.
                    var end = _points[_count - 1];
                    _points = _points.SetItem( _count - 1, new( end.X, end.Y + step.Amount - 20 ) );
                    _ink = null;

                    break;
                case Change.AnotherStroke:
                    _prototype = _prototype with { Id = ShapeId.New( ), Style = _prototype.Style with { Opacity = step.Amount % 2 == 0 ? 1 : 0.4f } };
                    _count = step.Amount;
                    _blocks = null;
                    _ink = null;

                    break;
                case Change.BeneathMoves:
                    _beneath = _beneath with { Placement = new( new( step.Amount * 9, 110 + step.Amount ), 0 ) };

                    break;
            }
        }

        internal ImmutableArray<DisplayNode> Frame( )
        {
            _ink ??= new DisplayNode( new( NodeLayer.Live, InkNodeName, 0 ), Bounds( ), NodeSpace.World, Ink( ) );

            return ComposerTests.Frame( [_beneath], _ink, board: Board );
        }

        /// <summary>The ink's points so far, with the blocks sealed so far extended to every full block of 32, and Shape Pen's stable coverage.</summary>
        private InkVisual Ink( )
        {
            var sealedCount = (_count - 1) / BlockSize * BlockSize;
            for ( var first = _blocks?.Count ?? 0; first < sealedCount; first += BlockSize )
            {
                _blocks = new( _points.Slice( first, BlockSize ), _blocks );
            }

            return new( _prototype, _blocks, _points[sealedCount.._count] ) { StableCoverage = true };
        }

        /// <summary>Where the ink so far stands in the scene, widened by half its width, as the stroke session reports it.</summary>
        private Rect2 Bounds( )
        {
            var origin = _prototype.Placement.Origin;
            var bounds = Rect2.FromPoints( _points[0], _points[0] );
            for ( var index = 1; index < _count; index++ )
            {
                bounds = bounds.Union( Rect2.FromPoints( _points[index], _points[index] ) );
            }

            return bounds
                .Translate( new( origin.X, origin.Y ) )
                .Inflate( _prototype.Style.Width / 2 );
        }

        private static Point2 Wave( int index ) => new( index * 2.4f, 40 * MathF.Sin( index / 7f ) );
    }
}
