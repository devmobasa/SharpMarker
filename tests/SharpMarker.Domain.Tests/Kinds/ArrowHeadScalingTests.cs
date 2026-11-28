using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.TestSupport;

namespace SharpMarker.Domain.Tests;

public sealed class ArrowHeadScalingTests
{
    private static readonly ShapeContext Context = new( new TestTextLayout( ), _ => null );

    private static readonly float Cosine = MathF.Cos( 28 * MathF.PI / 180 );

    private static readonly float Sine = MathF.Sin( 28 * MathF.PI / 180 );

    private static ArrowShape Arrow( float width, ArrowStyle style = ArrowStyle.Standard, float length = 500, ArrowHeads heads = ArrowHeads.End ) => new( )
    {
        Id = ShapeId.New( ),
        Placement = default,
        Style = Session
                .Create( )
                .Tools.StyleFor( Tool.Arrow ) with
        {
            Width = width
        },
        Start = default,
        End = new( length, 0 ),
        ArrowStyle = style,
        Heads = heads,
        Bend = 0.4f
    };

    [Theory]
    [InlineData( 2, 32 )]
    [InlineData( 8, 32 )]
    [InlineData( 19, 57 )]
    [InlineData( 40, 120 )]
    public void TheStoredHeadLengthIsAMinimumThatGrowsToThreeStrokeWidths( float width, float expected )
    {
        // The default 32 px minimum wins until 3 × width is longer. The 500 px chord keeps the 30% cap (150 px) out of play.
        var arrow = Arrow( width );
        var vertices = ArrowKind.Vertices( arrow );
        var depth = expected * Cosine;
        var halfBase = expected * Sine;
        Assert.Equal( expected, ArrowHeadGeometry.EffectiveLength( arrow ) );
        Assert.Equal( expected, ArrowHeadGeometry.Length( arrow ) );
        Assert.Equal( 32, arrow.HeadLength );
        Assert.Equal( new Point2( 500, 0 ), vertices[3] );
        Assert.InRange( (vertices[2] - vertices[3]).Length, expected - 0.001f, expected + 0.001f );
        Assert.InRange( 500 - vertices[2].X, depth - 0.001f, depth + 0.001f );
        Assert.InRange( vertices[2].Y, halfBase - 0.001f, halfBase + 0.001f );
        Assert.InRange( vertices[4].Y, -halfBase - 0.001f, -halfBase + 0.001f );
        Assert.True( 2 * halfBase > width, "The head base must be wider than the shaft." );

        // Bounds use the same scaled head.
        var bounds = new ArrowKind( ).LocalBounds( arrow, Context );
        Assert.InRange( bounds.Top, -halfBase - 0.001f, -halfBase + 0.001f );
        Assert.InRange( bounds.Bottom, halfBase - 0.001f, halfBase + 0.001f );
    }

    [Theory]
    [InlineData( ArrowStyle.Standard )]
    [InlineData( ArrowStyle.Pointy )]
    [InlineData( ArrowStyle.Curved )]
    public void ShortArrowsKeepTheThirtyPercentCapAndAHeadWiderThanTheShaft( ArrowStyle style )
    {
        // 40 px on a 100 px chord: 3 × 40 = 120 is capped at 30, and each half-base widens from 30 × sin 28° to 0.6 × 40 = 24.
        var arrow = Arrow( 40, style, 100 );
        var head = ArrowHeadGeometry.EndHead( arrow )!.Value;
        var depth = 30 * Cosine;
        Assert.Equal( 120, ArrowHeadGeometry.EffectiveLength( arrow ) );
        Assert.Equal( 30, ArrowHeadGeometry.Length( arrow ), 0.001f );
        Assert.InRange( Dot( head.Left - head.Tip, head.Back ), depth - 0.001f, depth + 0.001f );
        Assert.InRange( MathF.Abs( Dot( head.Left - head.Tip, Side( head ) ) ), 23.999f, 24.001f );
        Assert.InRange( head.ShoulderHalfWidth, 0, 20 );
    }

    [Theory]
    [InlineData( ArrowStyle.Standard )]
    [InlineData( ArrowStyle.Pointy )]
    [InlineData( ArrowStyle.Curved )]
    public void TheShaftEndsInsideEveryHeadAtEveryWidthAngleAndLength( ArrowStyle style )
    {
        float[] widths = [1, 2, 4, 8, 12, 19, 25, 40, 50];
        float[] lengths = [20, 60, 150, 400];
        float[] angles = [5, 28, 60, 85];
        ArrowHeads[] choices = [ArrowHeads.End, ArrowHeads.Start, ArrowHeads.Both];
        foreach ( var (width, length, angle, heads) in from width in widths
                                                       from length in lengths
                                                       from angle in angles
                                                       from heads in choices
                                                       select (width, length, angle, heads) )
        {
            var arrow = Arrow( width, style, length, heads ) with { HeadAngle = angle };
            var shaft = ArrowHeadGeometry.Shaft( arrow );
            if ( shaft.Start == shaft.End )
            {
                // Only a chord shorter than three widths can be covered by its heads and keep no shaft between them.
                Assert.True( length < 3 * width, $"Only a chord shorter than its head can lose the shaft: {width}, {length}, {angle}." );

                continue;
            }

            if ( ArrowHeadGeometry.EndHead( arrow ) is { } end )
            {
                AssertEndsInside( arrow, end, shaft.End, shaft.End - shaft.Control, shaft.EndHalfWidth );
            }

            if ( ArrowHeadGeometry.StartHead( arrow ) is { } start )
            {
                AssertEndsInside( arrow, start, shaft.Start, shaft.Start - shaft.Control, shaft.StartHalfWidth );
            }
        }
    }

    private static void AssertEndsInside( ArrowShape arrow, ArrowHead head, Point2 end, Vector2 tangent, float half )
    {
        var label = $"{arrow.ArrowStyle} {arrow.Heads} width {arrow.Style.Width}, chord {arrow.End.X}, angle {arrow.HeadAngle}";
        Assert.True( Dot( end - head.Tip, head.Back ) > 0, "The shaft reaches past the tip: " + label );
        var across = new Vector2( -tangent.Y, tangent.X ) * (half / tangent.Length);
        foreach ( var corner in ( ReadOnlySpan<Point2> ) [end + across, end + across * -1] )
        {
            if ( head.Open )
            {
                // The butt end sits on the stroked wings' vertex, whose round stroke covers every point within half a width.
                Assert.True( (corner - head.Inner).Length <= arrow.Style.Width / 2 + 0.01f, "The shaft end leaves the wings: " + label );
            }
            else
            {
                Assert.True( InsideDart( head, corner ), "The shaft end leaves the dart: " + label );
            }
        }
    }

    private static bool InsideDart( ArrowHead head, Point2 point )
    {
        // Split along the tip-notch diagonal, which lies inside both a swept dart and a kite.
        return Inside( head.Tip, head.Right, head.Inner, point ) || Inside( head.Tip, head.Inner, head.Left, point );
    }

    private static bool Inside( Point2 a, Point2 b, Point2 c, Point2 point )
    {
        static float Cross( Point2 start, Point2 end, Point2 probe ) =>
            (end.X - start.X) * (probe.Y - start.Y) - (end.Y - start.Y) * (probe.X - start.X);

        const float slack = 0.01f;
        var first = Cross( a, b, point ) / (b - a).Length;
        var second = Cross( b, c, point ) / (c - b).Length;
        var third = Cross( c, a, point ) / (a - c).Length;

        return first >= -slack && second >= -slack && third >= -slack || first <= slack && second <= slack && third <= slack;
    }

    [Fact]
    public void ThickHeadsAreHitAcrossTheirScaledSizeButNotBeyondTheTip( )
    {
        // 19 px: head length 57, depth 57 cos 28° ≈ 50.3, half-base 57 sin 28° ≈ 26.8, dart notch 0.55 × 57 ≈ 31.4.
        var kind = new ArrowKind( );
        var pointy = Arrow( 19, ArrowStyle.Pointy, 400 );
        var standard = Arrow( 19, ArrowStyle.Standard, 400 );

        // Inside the dart's barb, 44 px back and 20 px out; the former 32 px head ended 28 px back.
        Assert.True( kind.HitTest( pointy, new( 356, 20 ), 0, Context ) );
        Assert.True( kind.HitTest( pointy, new( 356, -20 ), 0, Context ) );

        // Behind the barb's swept rear edge and outside the tapered shaft.
        Assert.False( kind.HitTest( pointy, new( 351, 12 ), 0, Context ) );

        // On a stroked wing 2 px inside the base corner.
        Assert.True( kind.HitTest( standard, new( 400 - 49.33f, 23.76f ), 0, Context ) );
        Assert.True( kind.HitTest( standard, new( 400 - 49.33f, -23.76f ), 0, Context ) );
        foreach ( var arrow in ( ReadOnlySpan<ArrowShape> ) [pointy, standard] )
        {
            Assert.True( kind.HitTest( arrow, new( 398, 0 ), 0, Context ) );
            Assert.False( kind.HitTest( arrow, new( 403, 0 ), 0, Context ) );
        }
    }

    private static Vector2 Side( ArrowHead head ) => new( head.Back.Y, -head.Back.X );

    private static float Dot( Vector2 a, Vector2 b ) => a.X * b.X + a.Y * b.Y;
}
