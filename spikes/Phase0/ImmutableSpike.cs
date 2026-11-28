using System.Collections.Immutable;

namespace SharpMarker.Spikes;

internal readonly record struct Point2( float X, float Y );

internal sealed record Stroke( int Id, ImmutableArray<Point2> Points, int Color );

internal sealed record ImmutableResult( int Shapes, int PointsPerStroke, int HistorySteps, long HistoryBytes, double EditUndoP95Ms, bool Passed );

internal static class ImmutableSpike
{
    public static ImmutableResult Run( )
    {
        // Each stroke owns its distinct 10k-point geometry; history shares these immutable arrays.
        var shapes = ImmutableArray.CreateBuilder<Stroke>( 10_000 );
        for ( var s = 0; s < 10_000; s++ )
        {
            var points = ImmutableArray.CreateBuilder<Point2>( 10_000 );
            for ( var p = 0; p < 10_000; p++ )
            {
                points.Add( new Point2( p, s + p * .001f ) );
            }

            shapes.Add( new Stroke( s, points.MoveToImmutable( ), 0x112233 ) );
        }

        var document = shapes.MoveToImmutable( );
        ImmutableArray<Stroke> current = document;
        var p95 = Benchmark.P95( ( ) =>
        {
            var before = current;
            current = current.SetItem( 5000, current[5000] with { Color = current[5000].Color + 1 } );
            Benchmark.Require( current[5000].Points == before[5000].Points, "style edit shares the geometry backing array" );
            current = before;
        } );

        GC.Collect( );
        GC.WaitForPendingFinalizers( );
        GC.Collect( );
        var initial = GC.GetTotalMemory( true );
        var history = new List<ImmutableArray<Stroke>>( 200 );
        for ( var i = 0; i < 200; i++ )
        {
            history.Add( current );
            current = current.SetItem( i, current[i] with { Color = i } );
        }

        var bytes = GC.GetTotalMemory( true ) - initial;
        for ( var i = history.Count - 1; i >= 0; i-- )
        {
            current = history[i];
        }

        Benchmark.Require( current == document, "undo restores the original snapshot" );
        GC.KeepAlive( history );
        GC.KeepAlive( document );

        return new( 10_000, 10_000, 200, bytes, p95, p95 < 2 && bytes < 50 * 1024 * 1024 );
    }
}
