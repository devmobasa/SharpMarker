using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

[Collection( HotPathMeasurement.CollectionName )]
public sealed class StrokeSmoothingMeasurements( ITestOutputHelper output )
{
    private const int PointCount = 10_000;

    [Theory]
    [InlineData( 0 )]
    [InlineData( 6 )]
    [Trait( "Category", "Measurement" )]
    public void FinishingALongPressureStroke( int passes )
    {
        var stroke = Stroke( );
        StrokeShape? result = null;
        output.WriteLine( HotPathMeasurement.Measure( $"smoothing {passes}", ( ) => result = StrokeSmoothing.Finish( stroke, passes ) ) );
        Assert.Equal( PointCount, result!.Points.Length );
        Assert.Equal( stroke.Pressure, result.Pressure );
    }

    [Theory]
    [InlineData( 0, 512 )]
    [InlineData( 6, 260_000 )]
    public void FinishingPressureInkAllocatesOnlyItsSmoothingBuffers( int passes, long budget )
    {
        var stroke = Stroke( );
        StrokeShape? result = null;
        var bytes = HotPathMeasurement.AllocatedBytes( ( ) => result = StrokeSmoothing.Finish( stroke, passes ) );

        Assert.Equal( PointCount, result!.Points.Length );
        Assert.Equal( stroke.Pressure, result.Pressure );
        Assert.True( bytes <= budget, $"Finishing with {passes} passes allocated {bytes} bytes; budget {budget}." );
    }

    private static StrokeShape Stroke( ) => new( )
    {
        Id = ShapeId.New( ),
        Placement = default,
        Style = ToolSettings.Create( ).StyleFor( Tool.Pen ),
        Points = [.. Enumerable.Range( 0, PointCount ).Select( index => new Point2( index, index % 2 ) )],
        Pressure = [.. Enumerable.Repeat( .5f, PointCount )]
    };
}
