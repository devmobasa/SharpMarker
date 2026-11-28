using System.Collections.Immutable;
using SharpMarker.Domain;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

public sealed class GestureDamageTests
{
    [Theory]
    [InlineData( 1 )]
    [InlineData( 2 )]
    public void MovingSpotlightDamagesOnlyTheHolesAndMatchesAnIndependentFullFrame( int scale )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var otherText = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var reference = new FrameComposer( otherText );
        using var target = new SKBitmap( 1000 * scale, 600 * scale, SKColorType.Bgra8888, SKAlphaType.Premul );
        using var expected = new SKBitmap( target.Info );
        var view = new Viewport( new( 1000, 600 ) );
        var document = ComposerTests.Frame( [ComposerTests.Box( 550, 250 )] );

        ImmutableArray<DisplayNode> Frame( int x ) => document.Add( new( new( NodeLayer.Presentation, "spotlight", 0 ), new( 0, 0, 1000, 600 ),
            NodeSpace.Screen, new PresentationVisual( PresentationKind.Spotlight, new( x, 300 ), 180, 160 / 255f ) ) );

        composer.Render( target, Frame( 500 ), view, scale );
        for ( var x = 510; x <= 560; x += 10 )
        {
            var frame = Frame( x );
            var result = composer.Render( target, frame, view, scale );
            Assert.True( result.Regions.Sum( box => box.Width * box.Height ) <= 145_000 * scale * scale );
            reference.Render( expected, frame, view, scale, forceFull: true );
            Assert.Equal( expected.Bytes, target.Bytes );
        }
    }

    [Fact]
    public void GrowingRoundInkUsesHalfWidthPaddingAndKeepsTheFullPaintedResult( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var otherText = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var reference = new FrameComposer( otherText );
        using var target = ComposerTests.Target( );
        using var expected = ComposerTests.Target( );
        var prototype = new StrokeShape
        {
            Id = ShapeId.New( ),
            Placement = default,
            Style = Session
                    .Create( )
                    .Tools.StyleFor( Tool.Pen ) with
            {
                Width = 6,
                Cap = LineCap.Round,
                Join = LineJoin.Round
            },
            Points = []
        };

        var view = new Viewport( new( 400, 300 ) );

        ImmutableArray<DisplayNode> Frame( ImmutableArray<Point2> points ) => ComposerTests
            .Frame( [] )
            .Add( new( new( NodeLayer.Live, "ink", 0 ), new( 80, 80, 250, 200 ), NodeSpace.World, new InkVisual( prototype, null, points ) ) );

        var points = ImmutableArray.Create( new Point2( 100, 100 ), new Point2( 110, 110 ) );
        composer.Render( target, Frame( points ), view );
        var frame = Frame( points.Add( new( 120, 100 ) ) );
        var result = composer.Render( target, frame, view );
        Assert.True( result.DeviceDamage!.Value.Width <= 32 );
        reference.Render( expected, frame, view, forceFull: true );
        Assert.Equal( expected.Bytes, target.Bytes );
    }
}
