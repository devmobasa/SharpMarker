using System.Collections.Immutable;
using CsCheck;
using SkiaSharp;
using Wayscriber.Config;
using Wayscriber.Domain;
using Wayscriber.TestSupport;

namespace Wayscriber.Rendering.Tests;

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
    /// Single edge pixels that Skia rounds the other way when the same ink is painted under another clip. Each has its centre within 0.2 device
    /// pixels of the ink's edge, and the whole path painted by Skia alone under the same clips differs at the same pixels. Strays outside a
    /// later repaint stay, so a frame counts those of every growth since its last full paint, and a steep straight edge can add one every few
    /// rows. The most measured in one frame is 7, at scale 2 (seed bvCt-HJgFiE5, before <see cref="Change.ChromeMoves"/> joined the changes);
    /// over about 500,000 random frames no frame had more than 4. Damage half a unit short of the ink's edge still fails at every scale.
    /// </summary>
    private const int StrayPixels = 7;

    /// <summary>
    /// Freehand runs with a halo stroke two aliased paths (halo and ink) under multi-rect damage clips, where Skia's region rasterizer can
    /// round up to 5 round-cap tangent pixels differently across both ends; missing or stale ink still changes hundreds.
    /// </summary>
    private const int FreehandStrayPixels = 8;

    /// <summary>
    /// Edges without antialiasing. Skia antialiases the curved edges of ink appended under a clip a little differently from ink painted
    /// at once, which is not what these runs look for.
    /// </summary>
    private static readonly Func<bool> Aliased = ( ) => false;

    private enum Change
    {
        Grows, FewerPoints, EndMoves, AnotherStroke, BeneathMoves, ChromeMoves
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

    [Theory]
    [InlineData( StrokeKind.Pen, 1f, StrokeHalo.On, 1f )]
    [InlineData( StrokeKind.Pen, 0.4f, StrokeHalo.On, 1.25f )]
    [InlineData( StrokeKind.Pen, 1f, StrokeHalo.Auto, 1.5f )]
    [InlineData( StrokeKind.Pen, 0.4f, StrokeHalo.Auto, 2f )]
    [InlineData( StrokeKind.Highlighter, 1f, StrokeHalo.Off, 1f )]
    [InlineData( StrokeKind.Highlighter, 0.4f, StrokeHalo.Off, 2f )]
    public void GeneratedFreehandInkWithMovingChromeMatchesAFreshComposer( StrokeKind kind, float opacity, StrokeHalo halo, float scale )
    {
        Gen
            .Select( Gen.Enum<Change>( ), Gen.Int[1, 40], ( change, amount ) => new Step( change, amount ) )
            .Array[6, 24]
            .Sample( steps => ExerciseFreehand( steps, kind, opacity, halo, scale ), iter: 25 );
    }

    private static void ExerciseFreehand( Step[] steps, StrokeKind kind, float opacity, StrokeHalo halo, float scale )
    {
        var asset = new AssetId( new string( 'd', 64 ) );
        var imageBytes = halo == StrokeHalo.Auto
            ? ScenePngBuilder.Image( 64, 48, PngColor.Rgba, ( x, y ) => (x / 8 + y / 8) % 2 == 0 ? SKColors.Black : SKColors.White )
            : null;

        Func<AssetId, ReadOnlyMemory<byte>?>? assets = imageBytes is null ? null : id => id == asset ? imageBytes : null;
        Func<InkColors> colors = ( ) => InkColors.For( ColorProfile.Normal, halo );
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text, assets: assets, antialiasing: Aliased, colors: colors );
        var info = new SKImageInfo( ( int ) (400 * scale), ( int ) (300 * scale), SKColorType.Bgra8888, SKAlphaType.Premul );
        using var expected = new SKBitmap( info );
        var targets = new[] { new SKBitmap( info ), new SKBitmap( info ), new SKBitmap( info ) };
        try
        {
            var viewport = new Viewport( new( 400, 300 ) );
            if ( imageBytes is not null )
            {
                viewport = viewport with { Frozen = new( asset, true ) };
            }

            var drawing = new Drawing( stableCoverage: false, kind: kind, fixedOpacity: opacity, liveBackdrop: imageBytes is not null, withChrome: true );
            var frameIndex = 0;
            composer.Render( targets[frameIndex++ % targets.Length], drawing.Frame( ), viewport, scale );

            foreach ( var step in steps )
            {
                drawing.Apply( step );
                var frame = drawing.Frame( );
                var actual = targets[frameIndex++ % targets.Length];
                composer.Render( actual, frame, viewport, scale );
                RenderFresh( expected, frame, viewport, scale, assets, colors );

                FramePixels.AssertSame( expected, actual, $"Freehand {kind} (opacity {opacity}, halo {halo}) at scale {scale} after {step}", DumpName,
                    FreehandStrayPixels );
            }
        }
        finally
        {
            foreach ( var target in targets )
            {
                target.Dispose( );
            }
        }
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

    [Fact]
    public void MiterJoinHaloStaysIntactUnderPartialClip( )
    {
        var stroke = new StrokeShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 20, 10 ), 0 ),
            Kind = StrokeKind.Pen,
            Points = [],
            Style = new( new( 250, 250, 250 ), 0.5f, null, 1, LineCap.Square, LineJoin.Miter )
        };

        // Six sharp miter spikes (miter ratio 3.88 < Skia's limit 4) in Block 0: old padding is 4*0.5+2 = 4, while the halo tip reaches ~6.8.
        var builder = ImmutableArray.CreateBuilder<Point2>( 40 );
        for ( var spike = 0; spike < 6; spike++ )
        {
            var top = 6 + spike * 22;
            builder.Add( new( 40, top ) );
            builder.Add( new( 100, top + 16 ) );
            builder.Add( new( 40, top + 32 ) );
        }

        while ( builder.Count < 32 )
        {
            builder.Add( new( 10 + builder.Count * 0.5f, 10 ) );
        }

        for ( var index = 32; index < 40; index++ )
        {
            builder.Add( new( 10, 140 + (index - 32) * 3 ) );
        }

        var points = builder.MoveToImmutable( );
        var block = new InkBlock( points.Slice( 0, 32 ), null );
        var visual = new InkVisual( stroke, block, points[32..] );
        var inkNode = new DisplayNode( new( NodeLayer.Live, "live-miter", 0 ), new( 10, 0, 160, 180 ), NodeSpace.World, visual );
        var board = new Rgba( 255, 255, 255 );
        var viewport = new Viewport( new( 240, 190 ) );
        var colors = ( ) => InkColors.For( ColorProfile.Normal, StrokeHalo.On );

        // PaintedBounds inflates Bounds by 2 (Left = 125, local x = 105 > old padding 104), so Block 0 is culled without halo reach.
        var coveredChip = new DisplayNode( new( NodeLayer.Chrome, "chip", 0 ), new( 127, 16, 155, 164 ), NodeSpace.Screen,
            new WidgetVisual( WidgetKind.Swatch, "" ) { Color = new( 30, 90, 210 ) } );

        var movedChip = coveredChip with { Bounds = new( 185, 135, 215, 165 ) };
        var frame1 = ComposerTests.Frame( [], inkNode, board: board ).Add( coveredChip );
        var frame2 = ComposerTests.Frame( [], inkNode, board: board ).Add( movedChip );

        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text, antialiasing: Aliased, colors: colors );
        using var actual = new SKBitmap( 480, 380, SKColorType.Rgba8888, SKAlphaType.Premul );
        using var expected = new SKBitmap( actual.Info );

        composer.Render( actual, frame1, viewport, 2 );
        composer.Render( actual, frame2, viewport, 2 );
        RenderFresh( expected, frame2, viewport, 2, colors: colors );

        var haloPixels = 0;
        for ( var y = 32; y < 328; y++ )
        {
            for ( var x = 250; x < 276; x++ )
            {
                if ( expected.GetPixel( x, y ) != new SKColor( 255, 255, 255, 255 ) )
                {
                    haloPixels++;
                }
            }
        }

        Assert.True( haloPixels > 20, $"Expected visible miter halo pixels in uncovered strip, found {haloPixels}" );
        FramePixels.AssertSame( expected, actual, "Miter-join halo tip under partial clip", DumpName );
    }

    /// <summary>The frame as a new composer paints it in full, sharing no live raster or index with the composer under test.</summary>
    private static void RenderFresh( SKBitmap target, ImmutableArray<DisplayNode> frame, Viewport viewport, float scale,
        Func<AssetId, ReadOnlyMemory<byte>?>? assets = null, Func<InkColors>? colors = null )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text, assets: assets, antialiasing: Aliased, colors: colors );
        composer.Render( target, frame, viewport, scale, forceFull: true );
    }

    /// <summary>
    /// The ink being drawn and the shape beneath it, which each step changes. Like the stroke session, it shares the ink's sealed blocks from
    /// frame to frame and keeps the ink's node while the ink is unchanged.
    /// </summary>
    private sealed class Drawing
    {
        private static readonly Rgba Board = new( 236, 240, 232 );

        private readonly bool _stableCoverage;

        private readonly float? _fixedOpacity;

        private readonly bool _liveBackdrop;

        private readonly bool _withChrome;

        private ImmutableArray<Point2> _points = [.. Enumerable.Range( 0, MostPoints ).Select( Wave )];

        private int _count = 2;

        private InkBlock? _blocks;

        private DisplayNode? _ink;

        private StrokeShape _prototype;

        private RectangleShape _beneath = ComposerTests.Box( 60, 120 );

        private Point2 _chromeAt = new( 30, 125 );

        internal Drawing( bool stableCoverage = true, StrokeKind kind = StrokeKind.Pen, float? fixedOpacity = null, bool liveBackdrop = false,
            bool withChrome = false )
        {
            _stableCoverage = stableCoverage;
            _fixedOpacity = fixedOpacity;
            _liveBackdrop = liveBackdrop;
            _withChrome = withChrome;
            var baseStroke = PressurePaintingTests.Stroke( );
            _prototype = baseStroke with
            {
                Kind = kind,
                Placement = new( new( 20, 150 ), 0 ),
                Points = [],
                Pressure = null,
                Style = baseStroke.Style with { Width = 12, Opacity = fixedOpacity ?? baseStroke.Style.Opacity }
            };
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
                    var opacity = _fixedOpacity ?? (step.Amount % 2 == 0 ? 1 : 0.4f);
                    _prototype = _prototype with { Id = ShapeId.New( ), Style = _prototype.Style with { Opacity = opacity } };
                    _count = step.Amount;
                    _blocks = null;
                    _ink = null;

                    break;
                case Change.BeneathMoves:
                    _beneath = _beneath with { Placement = new( new( step.Amount * 9, 110 + step.Amount ), 0 ) };

                    break;
                case Change.ChromeMoves:
                    _chromeAt = new( 15 + step.Amount * 8, 95 + step.Amount * 2 );

                    break;
            }
        }

        internal ImmutableArray<DisplayNode> Frame( )
        {
            _ink ??= new DisplayNode( new( NodeLayer.Live, InkNodeName, 0 ), Bounds( ), NodeSpace.World, Ink( ) );
            var frame = _liveBackdrop
                ? ComposerTests.Frame( [_beneath], _ink, backdrop: Backdrop.Live )
                : ComposerTests.Frame( [_beneath], _ink, board: Board );

            if ( _withChrome )
            {
                var chip = new DisplayNode( new( NodeLayer.Chrome, "chip", 0 ),
                    new( _chromeAt.X, _chromeAt.Y, _chromeAt.X + 46, _chromeAt.Y + 46 ), NodeSpace.Screen,
                    new WidgetVisual( WidgetKind.Swatch, "" ) { Color = new( 30, 90, 210 ) } );

                frame = frame.Add( chip );
            }

            return frame;
        }

        /// <summary>The ink's points so far, with the blocks sealed so far extended to every full block of 32.</summary>
        private InkVisual Ink( )
        {
            var sealedCount = (_count - 1) / BlockSize * BlockSize;
            for ( var first = _blocks?.Count ?? 0; first < sealedCount; first += BlockSize )
            {
                _blocks = new( _points.Slice( first, BlockSize ), _blocks );
            }

            return new( _prototype, _blocks, _points[sealedCount.._count] ) { StableCoverage = _stableCoverage };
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
