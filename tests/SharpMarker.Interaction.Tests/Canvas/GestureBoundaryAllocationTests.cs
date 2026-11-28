using System.Collections.Immutable;
using System.Diagnostics;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// What the motion tests warm past: a stroke's press and first frame, and its release, commit and next frame, at 10 and 10,000 shapes on
/// one page and on twenty. Each budget is absolute, so a cost that is the same at every size still shows.
/// </summary>
public sealed class GestureBoundaryAllocationTests( ITestOutputHelper output )
{
    private const int OtherPageShapes = 1_000;

    private const long PressBudget = 49_152;

    private const long SmallReleaseBudget = 61_440;

    private const long PagedReleaseBudget = 2_211_840;

    private const long LargeReleaseBudget = 3_670_016;

    private const long LargePagedReleaseBudget = 5_767_168;

    [Theory]
    [InlineData( 10, 1 )]
    [InlineData( 10_000, 1 )]
    [InlineData( 10, 20 )]
    [InlineData( 10_000, 20 )]
    public void AStrokesPressAndFirstFrameHaveABudgetThatDoesNotGrowWithTheSession( int shapes, int pages )
    {
        var boundary = Least( shapes, pages );
        output.WriteLine( $"{shapes} shapes on {pages} pages: press and frame {boundary.Press} bytes in {boundary.PressMs:F2} ms" );
        Assert.True( boundary.Press <= PressBudget, $"press and first frame: {boundary.Press} bytes" );
    }

    [Theory]
    [InlineData( 10, 1, SmallReleaseBudget )]
    [InlineData( 10_000, 1, LargeReleaseBudget )]
    [InlineData( 10, 20, PagedReleaseBudget )]
    [InlineData( 10_000, 20, LargePagedReleaseBudget )]
    public void AStrokesReleaseCommitAndNextFrameHaveABudget( int shapes, int pages, long budget )
    {
        var boundary = Least( shapes, pages );
        output.WriteLine( $"{shapes} shapes on {pages} pages: release, commit and frame {boundary.Release} bytes in {boundary.ReleaseMs:F2} ms" );
        Assert.True( boundary.Release <= budget, $"release, commit and next frame: {boundary.Release} bytes" );
    }

    /// <summary>
    /// The least of three strokes, each on a session of its own after one stroke there warmed it: a one-time JIT or first-use allocation is not
    /// a cost of the boundary, which every stroke pays.
    /// </summary>
    private static Boundary Least( int shapes, int pages )
    {
        Measure( shapes, pages );
        var samples = Enumerable
            .Range( 0, 3 )
            .Select( _ => Measure( shapes, pages ) )
            .ToArray( );

        return new( samples.Min( sample => sample.Press ), samples.Min( sample => sample.Release ), samples.Min( sample => sample.PressMs ),
            samples.Min( sample => sample.ReleaseMs ) );
    }

    private static Boundary Measure( int count, int pages )
    {
        var s = Start( count, pages );
        Stroke( s, 300 );
        s.App.Build( );

        var watch = Stopwatch.StartNew( );
        var before = GC.GetAllocatedBytesForCurrentThread( );
        s.Press( 300, 350 );
        s.App.Build( );
        var press = GC.GetAllocatedBytesForCurrentThread( ) - before;
        var pressMs = watch.Elapsed.TotalMilliseconds;

        Draw( s, 350 );

        watch.Restart( );
        before = GC.GetAllocatedBytesForCurrentThread( );
        s.Release( );
        s.App.Build( );
        var release = GC.GetAllocatedBytesForCurrentThread( ) - before;
        var releaseMs = watch.Elapsed.TotalMilliseconds;

        Assert.Equal( count + 2, s.Scene.Shapes.Length );

        return new( press, release, pressMs, releaseMs );
    }

    private static void Stroke( Scenario s, float y )
    {
        s.Press( 300, y );
        Draw( s, y );
        s.Release( );
    }

    private static void Draw( Scenario s, float y )
    {
        for ( var step = 1; step <= 20; step++ )
        {
            s.Move( 300 + step * 4, y + step );
            s.App.Build( );
        }
    }

    /// <summary>A Pen session whose first page holds <paramref name="count"/> rectangles far from the stroke, and each other page a thousand.</summary>
    internal static Scenario Start( int count, int pages, AppConfig? config = null )
    {
        var session = Session.Create( );
        var style = session.Tools.StyleFor( Tool.Rectangle );
        var scenes = Enumerable
            .Range( 0, pages )
            .Select( page => Scene.Create( "Page " + page ) with { Shapes = Shapes( page == 0 ? count : OtherPageShapes, style ) } )
            .ToArray( );

        session = session.WithPages( scenes );
        var start = config ?? new( );

        return Scenario
            .Start( start with { Session = start.Session with { MaxShapesPerPage = count + 10 } }, session: session )
            .Command( CommandNames.EnterPenMode );
    }

    private static ImmutableArray<Shape> Shapes( int count, Style style ) =>
    [
        .. Enumerable
            .Range( 0, count )
            .Select( index => ( Shape ) new RectangleShape
            {
                Id = ShapeId.New( ),
                Style = style,
                Placement = new( new( 20_000 + index % 100 * 200, 20_000 + index / 100 * 200 ), 0 ),
                Size = new( 100, 50 )
            } )
    ];

    private readonly record struct Boundary( long Press, long Release, double PressMs, double ReleaseMs );
}
