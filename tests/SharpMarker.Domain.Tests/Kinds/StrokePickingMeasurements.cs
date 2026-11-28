using SharpMarker.Domain.Kinds;
using SharpMarker.TestSupport;

namespace SharpMarker.Domain.Tests;

[Collection( HotPathMeasurement.CollectionName )]
public sealed class StrokePickingMeasurements( ITestOutputHelper output )
{
    private static readonly ShapeKindRegistry Kinds = KindCatalog.Create( );

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    [Trait( "Category", "Measurement" )]
    public void MissingALongUprightStrokeThroughWorldPicking( bool pressure )
    {
        var stroke = StrokeMeasurementFixture.LongStroke( pressure );
        var name = pressure ? "world pressure stroke miss" : "world plain stroke miss";
        var measurement = HotPathMeasurement.Measure( name, ( ) => Assert.False( Kinds.WorldHitTest( stroke, new( 5050, 80 ), 0, null! ) ) );
        output.WriteLine( measurement );
    }

    [Fact]
    [Trait( "Category", "Measurement" )]
    public void PickingTheFirstSegmentOfALongUprightStrokeIsTheBestCase( )
    {
        var stroke = StrokeMeasurementFixture.LongStroke( );
        Action pick = ( ) => Assert.True( Kinds.WorldHitTest( stroke, new( 50, 60 ), 0, null! ) );

        var measurement = HotPathMeasurement.Measure( "world first-segment hit (best case)", pick );
        output.WriteLine( measurement );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    [Trait( "Category", "Measurement" )]
    public void MissingALongStrokeInLocalCoordinates( bool pressure )
    {
        var stroke = StrokeMeasurementFixture.LongStroke( pressure );
        var kind = Kinds.For( stroke );
        var name = pressure ? "local pressure stroke miss" : "local plain stroke miss";
        output.WriteLine( HotPathMeasurement.Measure( name, ( ) => Assert.False( kind.HitTest( stroke, new( 5000, 20 ), 0, null! ) ) ) );
    }
}
