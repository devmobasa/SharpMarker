using System.Collections.Immutable;
using CsCheck;
using SkiaSharp;
using Wayscriber.Domain;

namespace Wayscriber.Rendering.Tests;

/// <summary>
/// Partial damage for axis-aligned selection frames stays along their edges and handle line. Rotated frames and upright frames containing
/// rotated outlines fall back to whole-node damage so clipped slanted lines match fresh full frames exactly.
/// </summary>
public sealed class SelectionOutlineDamageTests
{
    private const int OutputWidth = 640;

    private const int OutputHeight = 480;

    private readonly record struct FrameStep(
        bool Present,
        bool Outlined,
        bool RotateHandle,
        float FrameAngle,
        float OutlineAngle,
        float ShiftX,
        float ShiftY,
        bool Chip,
        float ChipX,
        float ChipY );

    [Theory]
    [InlineData( 1f )]
    [InlineData( 5f / 3f )]
    public void ShowingAndHidingOutlinesDamagesOnlyTheirEdges( float scale )
    {
        using var frames = new IncrementalFrames( OutputWidth, OutputHeight, scale );
        var shared = SharedNode( [LeftOutline( ), RightOutline( )], null );
        frames.Render( ComposerTests.Frame( [] ).Add( shared ) );

        var plain = SharedNode( [], null );
        frames.Render( ComposerTests.Frame( [] ).Add( plain ) );

        var center = new Point2( 320 * scale, 240 * scale );
        Assert.DoesNotContain( frames.Regions, region => region.Contains( center ) );
    }

    [Theory]
    [InlineData( 1f )]
    [InlineData( 5f / 3f )]
    public void UnrelatedDamageInsideAnUprightFrameDoesNotDamageItsEdges( float scale )
    {
        using var frames = new IncrementalFrames( OutputWidth, OutputHeight, scale );
        var selection = SharedNode( [LeftOutline( ), RightOutline( )], null );
        var first = ComposerTests.Frame( [] ).Add( selection );
        frames.Render( first );

        var chip = new DisplayNode( new( NodeLayer.Chrome, "chip", 0 ), new( 300, 225, 340, 255 ), NodeSpace.Screen,
            new VeilVisual( 120, 4 ) );

        frames.Render( first.Add( chip ) );

        Assert.DoesNotContain( frames.Regions, region => region.Contains( new Point2( 110 * scale, 240 * scale ) ) );
        Assert.DoesNotContain( frames.Regions, region => region.Contains( new Point2( 530 * scale, 240 * scale ) ) );
    }

    [Theory]
    [InlineData( 1f )]
    [InlineData( 5f / 3f )]
    [InlineData( 2f )]
    public void OverSixtyFourOutlinesMatchFreshFramesAcrossEdgeCrossingChrome( float scale )
    {
        var outlines = Enumerable
            .Range( 0, 80 )
            .Select( index =>
            {
                var left = 20 + index % 10 * 58;
                var top = 40 + index / 10 * 48;

                return new SelectionOutline( new( left, top ), new( left + 40, top ), new( left + 40, top + 30 ), new( left, top + 30 ) );
            } )
            .ToArray( );

        var first = ComposerTests.Frame( [] ).Add( SharedNode( outlines, null ) );
        var chip = new DisplayNode( new( NodeLayer.Chrome, "chip", 0 ), new( 90, 110, 210, 160 ), NodeSpace.Screen,
            new VeilVisual( 120, 4 ) );

        RenderStrictly( scale, [first, first.Add( chip ), ComposerTests.Frame( [] ).Add( SharedNode( [], null ) )] );
    }

    [Theory]
    [InlineData( 1f )]
    [InlineData( 5f / 3f )]
    [InlineData( 2f )]
    public void RandomSelectionFrameChangesAndEdgeCrossingChromeMatchFreshFramesExactly( float scale )
    {
        Steps( )
            .Sample( steps =>
            {
                var frames = new List<ImmutableArray<DisplayNode>>( steps.Length );
                foreach ( var step in steps )
                {
                    var nodes = ComposerTests.Frame( [] );
                    if ( step.Present )
                    {
                        nodes = nodes.Add( BuildNode( step ) );
                    }

                    if ( step.Chip )
                    {
                        var chipBounds = new Rect2( step.ChipX, step.ChipY, step.ChipX + 60, step.ChipY + 40 );
                        nodes = nodes.Add( new( new( NodeLayer.Chrome, "chip", 0 ), chipBounds, NodeSpace.Screen,
                            new VeilVisual( 120, 4 ) ) );
                    }

                    frames.Add( nodes );
                }

                RenderStrictly( scale, frames );
            }, iter: 40 );
    }

    private static void RenderStrictly( float scale, IReadOnlyList<ImmutableArray<DisplayNode>> frames )
    {
        var info = new SKImageInfo( ( int ) MathF.Round( OutputWidth * scale ), ( int ) MathF.Round( OutputHeight * scale ),
            SKColorType.Bgra8888, SKAlphaType.Premul );

        var viewport = new Viewport( new( OutputWidth, OutputHeight ) );
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var referenceText = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text, decodedAssets: _ => null );
        using var target = new SKBitmap( info );
        using var expected = new SKBitmap( info );

        for ( var frameIndex = 0; frameIndex < frames.Count; frameIndex++ )
        {
            var frame = frames[frameIndex];
            composer.Render( target, frame, viewport, scale );
            using var reference = new FrameComposer( referenceText, decodedAssets: _ => null );
            reference.Render( expected, frame, viewport, scale, forceFull: true );

            var actual = target.GetPixelSpan( );
            var want = expected.GetPixelSpan( );
            var maxDiff = 0;
            var diffBytes = 0;
            for ( var i = 0; i < actual.Length; i++ )
            {
                var diff = Math.Abs( actual[i] - want[i] );
                if ( diff > 0 )
                {
                    diffBytes++;
                    if ( diff > maxDiff )
                    {
                        maxDiff = diff;
                    }
                }
            }

            Assert.True( diffBytes == 0,
                $"Partial frame {frameIndex} differed from fresh full frame at scale {scale}: {diffBytes} bytes, max diff {maxDiff}." );
        }
    }

    private static Gen<FrameStep[]> Steps( ) => Gen
        .Select(
            Gen.Bool,
            Gen.Bool,
            Gen.Bool,
            Gen.OneOf( Gen.Const( 0f ), Gen.Float[-MathF.PI / 3, MathF.PI / 3] ),
            Gen.OneOf( Gen.Const( 0f ), Gen.Float[-MathF.PI / 3, MathF.PI / 3] ),
            Gen.Float[-160, 160],
            Gen.Float[-120, 120],
            Gen.Bool,
            Gen.Float[40, 540],
            Gen.Float[40, 400],
            ( present, outlined, handle, frameAngle, outlineAngle, dx, dy, chip, chipX, chipY ) =>
                new FrameStep( present, outlined, handle, frameAngle, outlineAngle, dx, dy, chip, chipX, chipY ) )
        .Array[4, 10];

    private static DisplayNode BuildNode( FrameStep step )
    {
        var center = new Point2( 320 + step.ShiftX, 240 + step.ShiftY );
        var frameRotate = Affine2.Rotation( step.FrameAngle, center );
        var outlineRotate = Affine2.Rotation( step.OutlineAngle, center );
        var box = new Rect2( center.X - 180, center.Y - 90, center.X + 180, center.Y + 90 );
        var topLeft = frameRotate.Transform( new Point2( box.Left, box.Top ) );
        var topRight = frameRotate.Transform( new Point2( box.Right, box.Top ) );
        var bottomRight = frameRotate.Transform( new Point2( box.Right, box.Bottom ) );
        var bottomLeft = frameRotate.Transform( new Point2( box.Left, box.Bottom ) );
        Point2? handle = step.RotateHandle ? frameRotate.Transform( new Point2( box.Center.X, box.Top - 24 ) ) : null;
        ImmutableArray<SelectionOutline> outlines = step.Outlined
            ?
            [
                RotateBox( new( box.Left - 4, box.Top - 4, box.Left + 70, box.Bottom + 4 ), outlineRotate ),
                RotateBox( new( box.Right - 70, box.Top - 4, box.Right + 4, box.Bottom + 4 ), outlineRotate )
            ]
            : [];

        var visual = new SelectionFrameVisual( topLeft, topRight, bottomRight, bottomLeft, handle ) { Objects = outlines };
        var damage = BoundsOf( topLeft, topRight, bottomRight, bottomLeft );
        foreach ( var outline in outlines )
        {
            damage = damage.Union( BoundsOf( outline.TopLeft, outline.TopRight, outline.BottomRight, outline.BottomLeft ) );
        }

        if ( handle is { } point )
        {
            damage = damage.Union( Rect2.FromPoints( point, point ).Inflate( 4 ) );
        }

        return new( new( NodeLayer.Live, "selection-frame", 0 ), damage.Inflate( 2 ), NodeSpace.Screen, visual );
    }

    private static SelectionOutline RotateBox( Rect2 box, Affine2 transform ) => new(
        transform.Transform( new Point2( box.Left, box.Top ) ),
        transform.Transform( new Point2( box.Right, box.Top ) ),
        transform.Transform( new Point2( box.Right, box.Bottom ) ),
        transform.Transform( new Point2( box.Left, box.Bottom ) ) );

    private static Rect2 BoundsOf( Point2 a, Point2 b, Point2 c, Point2 d ) => Rect2
        .FromPoints( a, c )
        .Union( Rect2.FromPoints( b, d ) );

    private static DisplayNode SharedNode( SelectionOutline[] outlines, Point2? handle )
    {
        var visual = new SelectionFrameVisual( new( 100, 120 ), new( 540, 120 ), new( 540, 360 ), new( 100, 360 ), handle )
        {
            Objects = [.. outlines]
        };

        return new( new( NodeLayer.Live, "selection-frame", 0 ), new( 98, 118, 542, 362 ), NodeSpace.Screen, visual );
    }

    private static SelectionOutline LeftOutline( ) => new( new( 100, 120 ), new( 190, 120 ), new( 190, 360 ), new( 100, 360 ) );

    private static SelectionOutline RightOutline( ) => new( new( 450, 120 ), new( 540, 120 ), new( 540, 360 ), new( 450, 360 ) );
}
