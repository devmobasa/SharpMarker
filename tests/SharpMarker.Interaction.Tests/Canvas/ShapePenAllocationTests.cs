using System.Collections;
using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class ShapePenAllocationTests
{
    [Fact]
    public void UnchangedFramesReuseTheSameRecognizedShape( )
    {
        var points = new Point2[] { new( 0, 0 ), new( 20, 1 ), new( 40, 2 ) };
        var ink = new StrokeShape
        {
            Id = ShapeId.New( ),
            Placement = default,
            Style = ToolSettings
                .Create( )
                .StyleFor( Tool.Pen ),
            Points = [.. points]
        };

        var memo = new RecognitionMemo( );
        var first = memo.Get( points, ink, 3 );
        Assert.IsType<LineShape>( first );
        Assert.Same( first, memo.Get( points, ink, 3 ) );
        points[2] = new( 40, 30 );
        Assert.Null( memo.Get( points, ink, 3 ) );
    }

    [Fact]
    public void FailedRecognitionCanRetryTheSameStroke( )
    {
        Point2[] samples = [new( 0, 0 ), new( 20, 1 ), new( 40, 2 )];
        var ink = new StrokeShape
        {
            Id = ShapeId.New( ),
            Placement = default,
            Points = [.. samples],
            Style = ToolSettings.Create( ).StyleFor( Tool.Pen )
        };

        var memo = new RecognitionMemo( );
        var source = new RetryPoints( samples );
        Assert.Throws<InvalidOperationException>( ( ) => memo.Get( source, ink, 3 ) );
        source.CanRead = true;
        Assert.IsType<LineShape>( memo.Get( source, ink, 3 ) );
    }

    [Fact]
    public void RecognitionMotionWithChangingChromeDoesNotGrowWithTheScene( )
    {
        // Warm both complete gesture paths before comparing steady-state work.
        // Tiered compilation can change LINQ iterator allocation during the first stroke.
        Measure( 10 );
        Measure( 10000 );
        var small = Measure( 10 );
        var large = Measure( 10000 );
        Assert.True( large <= small + 65536, $"small={small}, large={large}" );
        Assert.True( large < 2_000_000, $"96 recognition motions (20 KiB each) allocated {large} bytes" );
    }

    private static long Measure( int count )
    {
        var session = Session.Create( );
        var shapes = Enumerable
            .Range( 0, count )
            .Select( index => ( Shape ) new RectangleShape
            {
                Id = ShapeId.New( ),
                Style = session.Tools.StyleFor( Tool.Rectangle ),
                Placement = new( new( index % 100 * 6, index / 100 * 4 ), 0 ),
                Size = new( 3, 3 )
            } )
            .ToImmutableArray( );

        session = session with { Document = session.Document with { Scenes = [session.Document.Scenes[0] with { Shapes = shapes }] } };
        var s = Scenario
            .Start( new AppConfig { Session = new( ) { MaxShapesPerPage = count + 1 } }, session: session )
            .Key( TestKeys.S )
            .Press( 460, 300 );

        s.App.Build( );
        var start = GC.GetAllocatedBytesForCurrentThread( );
        for ( var index = 1; index <= 96; index++ )
        {
            var angle = Math.Tau * index / 96;
            s.Move( ( float ) (400 + 60 * Math.Cos( angle )), ( float ) (300 + 60 * Math.Sin( angle )) );
            s.App.Tell( index.ToString( System.Globalization.CultureInfo.InvariantCulture ) );
            s.App.Build( );
            s.App.Build( );
        }

        var bytes = GC.GetAllocatedBytesForCurrentThread( ) - start;
        s.Release( );
        Assert.Equal( count + 1, s.Scene.Shapes.Length );
        Assert.IsType<EllipseShape>( s.Scene.Shapes[^1] );
        Assert.Equal( 2, s.UndoCount );

        return bytes;
    }

    private sealed class RetryPoints( Point2[] samples ) : IReadOnlyList<Point2>
    {
        internal bool CanRead { get; set; }

        public int Count => samples.Length;

        public Point2 this[int index] => samples[index];

        public IEnumerator<Point2> GetEnumerator( )
        {
            if ( !CanRead )
            {
                throw new InvalidOperationException( "The samples could not be read." );
            }

            return (( IEnumerable<Point2> ) samples).GetEnumerator( );
        }

        IEnumerator IEnumerable.GetEnumerator( ) => GetEnumerator( );
    }
}
