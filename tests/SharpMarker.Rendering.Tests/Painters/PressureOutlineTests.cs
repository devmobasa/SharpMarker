using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Rendering.Painters;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>
/// The outline is checked against the segments' own hulls, never against another outline build. Both cases come from a merge review,
/// where simplifying 32-segment blocks dropped ink and filled an empty loop.
/// </summary>
public sealed class PressureOutlineTests
{
    [Fact]
    public void ALongStrokeKeepsEveryPartOfItsInk( )
    {
        var samples = new List<(float X, float Y, float Pressure)> { (50, 15, 1), (5, 45, .75f), (0, 15, 1), (45, 15, 1), (50, 10, .5f), (5, 45, 1) };
        while ( samples.Count < 33 )
        {
            samples.Add( samples.Count % 2 == 0 ? (6, 45, 1) : (5, 45, 1) );
        }

        var stroke = PressurePaintingTests.Stroke( ) with
        {
            Points = [.. samples.Select( sample => new Point2( sample.X, sample.Y ) )],
            Pressure = [.. samples.Select( sample => sample.Pressure )],
            Style = PressurePaintingTests.Stroke( ).Style with { Width = 20 }
        };

        using var outline = PressureInk.Build( PressureInk.Visual( stroke ) );

        Assert.True( outline.Contains( 53, 7.4f ) );
        AssertMatchesHulls( outline, Hulls( stroke ), new( -15, -5, 70, 60 ) );
    }

    [Fact]
    public void AnEmptyLoopBetweenSegmentsStaysEmpty( )
    {
        ImmutableArray<TaperedSegment> loop =
        [
            new( new( 0, 15 ), new( -5, 10 ), 10, 2.5f ),
            new( new( 20, 15 ), new( 30, 10 ), 10, 5 ),
            new( new( 5, 30 ), new( 10, 25 ), 10, 2.5f ),
            new( new( 30, 35 ), new( 25, 30 ), 10, 7.5f ),
            new( new( 10, 30 ), new( 5, 40 ), 7.5f, 7.5f )
        ];

        var distant = Enumerable
            .Range( 0, 27 )
            .Select( index => new TaperedSegment( new( 100 + 20 * index, 100 ), new( 101 + 20 * index, 100 ), 5, 5 ) );

        var segments = loop.AddRange( distant );
        using var builder = new PressureOutline( );
        foreach ( var segment in segments )
        {
            builder.Add( segment );
        }

        using var outline = builder.Snapshot( );

        Assert.False( outline.Contains( 9.4f, 20.5f ) );
        AssertMatchesHulls( outline, segments, new( -20, -5, 45, 55 ) );
    }

    private static List<TaperedSegment> Hulls( StrokeShape stroke )
    {
        var radius = stroke.Style.Width / 2;
        var result = new List<TaperedSegment>( );
        for ( var index = 1; index < stroke.Points.Length; index++ )
        {
            result.Add( new( stroke.Points[index - 1], stroke.Points[index], radius * stroke.Pressure!.Value[index - 1],
                radius * stroke.Pressure.Value[index] ) );
        }

        return result;
    }

    /// <summary>Every point well inside a hull is covered and every point well outside all of them is not; the band between is left to curves.</summary>
    private static void AssertMatchesHulls( SKPath outline, IReadOnlyList<TaperedSegment> hulls, Rect2 area )
    {
        for ( var y = area.Top; y <= area.Bottom; y += .5f )
        {
            for ( var x = area.Left; x <= area.Right; x += .5f )
            {
                var point = new Point2( x, y );
                if ( hulls.Any( hull => hull.HitTest( point, -.25f ) ) )
                {
                    Assert.True( outline.Contains( x, y ), $"Missing ink at {point}" );
                }
                else if ( !hulls.Any( hull => hull.HitTest( point, .25f ) ) )
                {
                    Assert.False( outline.Contains( x, y ), $"Extra ink at {point}" );
                }
            }
        }
    }
}
