using SharpMarker.Domain;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

public sealed class ArrowPainterTests
{
    [Theory]
    [InlineData( 1 )]
    [InlineData( 2 )]
    public void StandardSingleHeadKeepsItsDefaultSizeAndPaintsOnceToASharpTip( int scale )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var actual = ComposerTests.Target( scale );
        var arrow = new ArrowShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 100, 100 ), 0 ),
            Style = Session
                    .Create( )
                    .Tools.StyleFor( Tool.Arrow ) with
            {
                Opacity = 0.5f
            },
            End = new( 200, 0 ),
            Heads = ArrowHeads.End
        };

        composer.Render( actual, ComposerTests.Frame( [arrow], background: new TransparentBackground( ) ), new( new( 400, 300 ) ), scale );

        // At the default 6 px width the 32 px minimum still sets the head: its corners sit 32 px from the tip at 28°.
        var angle = 28 * MathF.PI / 180;
        var depth = 32 * MathF.Cos( angle );
        var halfBase = 32 * MathF.Sin( angle );

        byte Alpha( float x, float y ) => actual.GetPixel( ( int ) (x * scale), ( int ) (y * scale) ).Alpha;

        Assert.InRange( Alpha( 300 - depth + 3, 100 - halfBase + 4 ), 120, 128 );
        Assert.InRange( Alpha( 300 - depth + 3, 100 + halfBase - 4 ), 120, 128 );
        Assert.Equal( 0, Alpha( 300 - depth - 8, 100 - halfBase + 2 ) );

        // The shaft keeps its round tail cap, the mitred head ends on the tip, and overlapping parts are painted once.
        Assert.InRange( Alpha( 98, 100 ), 120, 128 );
        Assert.InRange( Alpha( 296, 100 ), 120, 128 );
        Assert.All( Enumerable.Range( 0, actual.Height ), y => Assert.Equal( 0, actual.GetPixel( 300 * scale, y )
            .Alpha ) );

        Assert.InRange( actual
            .Bytes.Where( ( _, index ) => index % 4 == 3 )
            .Max( ), 127, 128 );
    }

    [Theory]
    [InlineData( 0.5f, 128 )]
    [InlineData( 0f, 0 )]
    public void ArrowOpacityAppliesToTheLabelAndItsBoxTogether( float opacity, byte alpha )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var target = ComposerTests.Target( );
        var arrow = new ArrowShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 100, 100 ), 0 ),
            Style = Session
                    .Create( )
                    .Tools.StyleFor( Tool.Arrow ) with
            {
                Width = 2,
                Opacity = opacity
            },
            End = new( 200, 0 ),
            ArrowStyle = ArrowStyle.Curved,
            Bend = 0.5f,
            Label = 2
        };

        composer.Render( target, ComposerTests.Frame( [arrow], background: new TransparentBackground( ) ), new( new( 400, 300 ) ) );
        Assert.Equal( alpha, target.GetPixel( 200, 160 )
            .Alpha );
    }

    [Fact]
    public void NumberedCurveHasAContrastingBoxOutsideTheArc( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var target = ComposerTests.Target( );
        var arrow = new ArrowShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 100, 100 ), 0 ),
            Style = Session
                    .Create( )
                    .Tools.StyleFor( Tool.Arrow ) with
            {
                Width = 2,
                Opacity = 1
            },
            End = new( 200, 0 ),
            ArrowStyle = ArrowStyle.Curved,
            Bend = 0.5f,
            Label = 2
        };

        composer.Render( target, ComposerTests.Frame( [arrow], background: new TransparentBackground( ) ), new( new( 400, 300 ) ) );
        Assert.Equal( 255, target.GetPixel( 200, 160 )
            .Alpha );

        Assert.Equal( 0, target.GetPixel( 200, 100 )
            .Alpha );
    }

    [Theory]
    [InlineData( ArrowStyle.Curved, ArrowHeads.End )]
    [InlineData( ArrowStyle.Pointy, ArrowHeads.Both )]
    public void ArrowPixelsFollowTheArcAndDartWithoutTranslucentSeams( ArrowStyle style, ArrowHeads heads )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var target = ComposerTests.Target( );
        var arrow = new ArrowShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 100, 100 ), 0 ),
            Style = Session
                    .Create( )
                    .Tools.StyleFor( Tool.Arrow ) with
            {
                Width = 2,
                Opacity = 0.5f
            },
            End = new( 200, 0 ),
            ArrowStyle = style,
            Heads = heads,
            Bend = 0.5f
        };

        composer.Render( target, ComposerTests.Frame( [arrow], background: new TransparentBackground( ) ), new( new( 400, 300 ) ) );
        if ( style == ArrowStyle.Curved )
        {
            Assert.True( target.GetPixel( 200, 150 )
                             .Alpha >
                         80, "The visible arc must reach its midpoint." );

            Assert.Equal( 0, target.GetPixel( 200, 100 )
                .Alpha );
        }
        else
        {
            Assert.Equal( 0, target.GetPixel( 276, 104 )
                .Alpha );

            Assert.True( target.GetPixel( 290, 104 )
                             .Alpha >
                         80, "The dart tip must be filled." );
        }

        Assert.InRange( target
            .Bytes.Where( ( _, index ) => index % 4 == 3 )
            .Max( ), 120, 128 );
    }
}
