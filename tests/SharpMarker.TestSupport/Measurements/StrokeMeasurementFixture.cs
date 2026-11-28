using SharpMarker.Domain;

namespace SharpMarker.TestSupport;

public static class StrokeMeasurementFixture
{
    private const int PointCount = 10_000;

    private const int PressureSteps = 10;

    public static StrokeShape LongStroke( bool pressure = false ) => new( )
    {
        Id = ShapeId.New( ),
        Placement = new( new( 50, 60 ), 0 ),
        Style = ToolSettings.Create( ).StyleFor( Tool.Pen ),
        Points = [.. Enumerable.Range( 0, PointCount ).Select( index => new Point2( index, index % 2 ) )],
        Pressure = pressure ? [.. Enumerable.Range( 0, PointCount ).Select( index => (index % (PressureSteps + 1)) / ( float ) PressureSteps )] : null
    };
}
