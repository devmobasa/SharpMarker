using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Rendering.Painters;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

public sealed class ArrowScalingTests
{
    private static readonly float Cosine = MathF.Cos( 28 * MathF.PI / 180 );

    private static readonly float Sine = MathF.Sin( 28 * MathF.PI / 180 );

    private static ArrowShape Arrow( float width, ArrowStyle style, ArrowHeads heads, Point2 start, Point2 end, float opacity = 1 ) => new( )
    {
        Id = ShapeId.New( ),
        Placement = new( start, 0 ),
        Style = Session
                .Create( )
                .Tools.StyleFor( Tool.Arrow ) with
        {
            Width = width,
            Opacity = opacity
        },
        End = new Point2( 0, 0 ) + (end - start),
        ArrowStyle = style,
        Heads = heads,
        Bend = 0.3f
    };

    [Theory]
    [InlineData( ArrowStyle.Standard )]
    [InlineData( ArrowStyle.Pointy )]
    public void ThickArrowsStopAtTheirTipWithAHeadWiderThanTheShaft( ArrowStyle style )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var painter = new ShapePainter( text );
        using var target = ComposerTests.Target( );
        using ( var canvas = new SKCanvas( target ) )
        {
            canvas.Clear( SKColors.Transparent );
            painter.Paint( canvas, Arrow( 19, style, ArrowHeads.End, new( 60, 150 ), new( 340, 150 ) ) );
        }

        // 19 px: head length max(32, 3 × 19) = 57, so the base is 57 cos 28° behind the tip and 57 sin 28° to each side.
        var depth = 57 * Cosine;
        var halfBase = 57 * Sine;
        for ( var y = 0; y < target.Height; y++ )
        {
            for ( var x = 340; x < target.Width; x++ )
            {
                Assert.True( target.GetPixel( x, y )
                                 .Alpha ==
                             0, $"Coverage past the tip at ({x}, {y})." );
            }

            // In front of the base nothing, not even a round cap, may leave the head's outer edges.
            for ( var x = ( int ) MathF.Ceiling( 340 - depth ); x < 340; x++ )
            {
                var outer = (340 - x) * halfBase / depth;
                if ( MathF.Abs( y + 0.5f - 150 ) > outer + 1.5f )
                {
                    Assert.True( target.GetPixel( x, y )
                                     .Alpha ==
                                 0, $"Coverage outside the head at ({x}, {y})." );
                }
            }
        }

        Assert.True( target.GetPixel( 338, 150 )
                         .Alpha >
                     0, "The tip itself must be painted." );

        var head = Extent( target, ( int ) (340 - depth + 2) );
        var shaft = Extent( target, 200 );
        Assert.InRange( head, 2 * (depth - 2.5f) * halfBase / depth - 2, 2 * halfBase + 2 );
        Assert.InRange( shaft, 1, 19 + 2 );
    }

    private static int Extent( SKBitmap target, int x )
    {
        var painted = Enumerable
            .Range( 0, target.Height )
            .Where( y => target.GetPixel( x, y )
                             .Alpha >
                         0 )
            .ToArray( );

        return painted.Length == 0 ? 0 : painted[^1] - painted[0] + 1;
    }

    [Theory]
    [InlineData( LineCap.Round )]
    [InlineData( LineCap.Square )]
    [InlineData( LineCap.Butt )]
    public void PaintedBoundsContainEveryPixelOfEveryArrow( LineCap cap )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var painter = new ShapePainter( text );
        using var target = ComposerTests.Target( );
        float[] widths = [1, 8, 19, 50];
        float[] chords = [40, 260];
        foreach ( var (style, heads, width, chord) in from style in Enum.GetValues<ArrowStyle>( )
                                                      from heads in Enum.GetValues<ArrowHeads>( )
                                                      from width in widths
                                                      from chord in chords
                                                      select (style, heads, width, chord) )
        {
            var arrow = Arrow( width, style, heads, new( 200 - chord / 2, 150 ), new( 200 + chord / 2, 130 ) ) with
            {
                Placement = new( new( 200 - chord / 2, 150 ), 0.35f )
            };

            arrow = arrow with { Style = arrow.Style with { Cap = cap } };
            using ( var canvas = new SKCanvas( target ) )
            {
                canvas.Clear( SKColors.Transparent );
                painter.Paint( canvas, arrow );
            }

            var bounds = painter.PaintedBounds( arrow );
            var bytes = target.Bytes;
            var painted = 0;
            for ( var index = 3; index < bytes.Length; index += 4 )
            {
                if ( bytes[index] == 0 )
                {
                    continue;
                }

                painted++;
                var x = index / 4 % target.Width;
                var y = index / 4 / target.Width;
                Assert.True( x + 1 > bounds.Left && x < bounds.Right && y + 1 > bounds.Top && y < bounds.Bottom,
                    $"{style} {heads} {cap} width {width}, chord {chord} paints ({x}, {y}) outside {bounds}." );
            }

            Assert.True( painted > 0 );
        }
    }

    [Fact]
    public void AWidthOnlyChangeRebuildsTheCachedArrowOutline( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var reused = new ShapePainter( text );
        using var fresh = new ShapePainter( text );
        using var actual = ComposerTests.Target( );
        using var expected = ComposerTests.Target( );
        var thin = Arrow( 4, ArrowStyle.Pointy, ArrowHeads.Both, new( 60, 150 ), new( 340, 150 ) );
        var thick = thin with { Style = thin.Style with { Width = 19 } };
        using ( var canvas = new SKCanvas( actual ) )
        {
            reused.Paint( canvas, thin );
            canvas.Clear( SKColors.Transparent );
            reused.Paint( canvas, thick );
        }

        using ( var canvas = new SKCanvas( expected ) )
        {
            canvas.Clear( SKColors.Transparent );
            fresh.Paint( canvas, thick );
        }

        Assert.Equal( expected.Bytes, actual.Bytes );
    }

    [Theory]
    [InlineData( 4 )]
    [InlineData( 12 )]
    [InlineData( 19 )]
    [InlineData( 40 )]
    public void TranslucentArrowsPaintOnceAtEveryWidth( float width )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var target = new SKBitmap( 960, 620, SKColorType.Bgra8888, SKAlphaType.Premul );
        var shapes = Sheet( width, 0.5f );
        composer.Render( target, ComposerTests.Frame( shapes, background: new TransparentBackground( ) ), new( new( 960, 620 ) ) );
        var alpha = target
            .Bytes.Where( ( _, index ) => index % 4 == 3 )
            .ToArray( );

        Assert.InRange( alpha.Max( ), ( byte ) 127, ( byte ) 128 );
        Assert.True( alpha.Count( value => value == 128 ) > width * 600, "Every arrow must paint a visible body." );
        if ( Environment.GetEnvironmentVariable( "WAYSCRIBER_SCREENSHOT_OUTPUT" ) is not { } folder )
        {
            return;
        }

        // Owner-facing sheet: rows Standard, Pointy, Curved; columns End, Both at 50% opacity, and a short Start arrow.
        composer.Render( target, ComposerTests.Frame( Sheet( width, 1 ), background: new BoardBackground( new( 250, 250, 248 ) ) ), new( new( 960, 620 ) ) );
        Directory.CreateDirectory( folder );
        using var encoded = target.Encode( SKEncodedImageFormat.Png, 100 );
        File.WriteAllBytes( Path.Combine( folder, $"width-{width}.png" ), encoded.ToArray( ) );
    }

    private static ImmutableArray<Shape> Sheet( float width, float opacity )
    {
        var builder = ImmutableArray.CreateBuilder<Shape>( );
        ArrowStyle[] styles = [ArrowStyle.Standard, ArrowStyle.Pointy, ArrowStyle.Curved];
        for ( var row = 0; row < styles.Length; row++ )
        {
            var top = 40 + row * 200;
            builder.Add( Arrow( width, styles[row], ArrowHeads.End, new( 60, top + 110 ), new( 380, top + 30 ), opacity ) );
            builder.Add( Arrow( width, styles[row], ArrowHeads.Both, new( 440, top + 30 ), new( 760, top + 110 ), 0.5f ) );
            builder.Add( Arrow( width, styles[row], ArrowHeads.Start, new( 800, top + 20 ), new( 900, top + 120 ), opacity ) );
        }

        return builder.ToImmutable( );
    }
}
