using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.TestSupport;

namespace SharpMarker.Domain.Tests;

public sealed class PolygonGeneratorGeometryTests
{
    private static readonly ShapeContext Context = new( new TestTextLayout( ), _ => null );

    [Theory]
    [InlineData( PolygonGeneratorKind.Triangle )]
    [InlineData( PolygonGeneratorKind.Rhombus )]
    [InlineData( PolygonGeneratorKind.Parallelogram )]
    [InlineData( PolygonGeneratorKind.Freeform )]
    public void EveryGeneratorRejectsInvalidStoredSides( PolygonGeneratorKind kind )
    {
        Assert.Throws<ArgumentException>( ( ) => ToolSettings.Create( ) with { Polygon = new( kind, 99 ) } );
    }

    [Fact]
    public void ChangingRegularPolygonSidesPreservesItsCircumcircleThroughRoundTrips( )
    {
        var kind = new PolygonKind( );
        Shape shape = new PolygonShape
        {
            Id = ShapeId.New( ),
            Placement = default,
            Style = ToolSettings
                .Create( )
                .StyleFor( Tool.Polygon ),
            Generator = new( PolygonGeneratorKind.Regular, 5 ),
            Vertices = PolygonGeneratorGeometry.Regular( new( 100, 100, 200, 200 ), 5 )
        };

        foreach ( var sides in new[] { 6, 5, 3, 12, 5 } )
        {
            shape = kind.SetProperty( shape, new( "sides" ), new PropertyValue.Number( sides ), Context );
            var polygon = Assert.IsType<PolygonShape>( shape );
            Assert.Equal( sides, polygon.Vertices.Length );
            Assert.All( polygon.Vertices, point => Assert.InRange( (point - new Point2( 150, 150 )).Length, 49.999f, 50.001f ) );
            Assert.InRange( polygon.Vertices.Average( point => point.X ), 149.999f, 150.001f );
            Assert.InRange( polygon.Vertices.Average( point => point.Y ), 149.999f, 150.001f );
        }
    }

    [Theory]
    [InlineData( 100, 100 )]
    [InlineData( -100, 100 )]
    [InlineData( 100, -100 )]
    [InlineData( -100, -100 )]
    public void GeneratorVerticesFollowTheDragDirectionAndSpecifiedGeometry( float x, float y )
    {
        var start = new Point2( 200, 200 );
        var end = start + new Vector2( x, y );
        var triangle = PolygonGeneratorGeometry.Generate( new( PolygonGeneratorKind.Triangle ), start, end );
        Assert.Equal( new Point2( 200 + x / 2, 200 ), triangle[0] );
        Assert.All( triangle.Skip( 1 ), point => Assert.Equal( 200 + y, point.Y ) );
        var rhombus = PolygonGeneratorGeometry.Generate( new( PolygonGeneratorKind.Rhombus ), start, end );
        var center = new Point2( 200 + x / 2, 200 + y / 2 );
        Assert.All( rhombus, point => Assert.Equal( 50, MathF.Abs( point.X - center.X ) + MathF.Abs( point.Y - center.Y ) ) );
        var parallel = PolygonGeneratorGeometry.Generate( new( PolygonGeneratorKind.Parallelogram ), start, end );
        Assert.Equal( x > 0 ? 25 : 0, parallel[0].X - MathF.Min( start.X, end.X ) );
        for ( var sides = 3; sides <= 12; sides++ )
        {
            var regular = PolygonGeneratorGeometry.Generate( new( PolygonGeneratorKind.Regular, sides ), start, end );
            Assert.Equal( sides, regular.Length );
            Assert.All( regular, point => Assert.InRange( (point - center).Length, 49.999f, 50.001f ) );
            Assert.InRange( (regular[0] - new Point2( center.X, center.Y - 50 )).Length, 0, 0.001f );
        }
    }

    [Fact]
    public void ShiftMakesAnEquilateralTriangleAndASquareRhombus( )
    {
        var points = PolygonGeneratorGeometry.Generate( new( PolygonGeneratorKind.Triangle ), new( 200, 200 ), new( 300, 240 ), true );
        Assert.InRange( (points[1] - points[0]).Length, 99.999f, 100.001f );
        Assert.InRange( (points[2] - points[0]).Length, 99.999f, 100.001f );
        Assert.Equal( 100, (points[2] - points[1]).Length );
        var rhombus = PolygonGeneratorGeometry.Generate( new( PolygonGeneratorKind.Rhombus ), new( 200, 200 ), new( 240, 300 ), true );
        Assert.Equal( 100, rhombus.Max( point => point.X ) - rhombus.Min( point => point.X ) );
        Assert.Equal( 100, rhombus.Max( point => point.Y ) - rhombus.Min( point => point.Y ) );
    }

    [Fact]
    public void FilledAndOutlinePolygonInteriorsHaveDifferentHitContracts( )
    {
        var shape = new PolygonShape
        {
            Id = ShapeId.New( ),
            Placement = default,
            Style = Session
                    .Create( )
                    .Tools.StyleFor( Tool.Polygon ) with
            {
                Width = 2
            },
            Vertices = [new( 0, 0 ), new( 100, 0 ), new( 100, 100 ), new( 0, 100 )],
            Generator = new( PolygonGeneratorKind.Freeform )
        };

        var kind = new PolygonKind( );
        Assert.False( kind.HitTest( shape, new( 50, 50 ), 1, Context ) );
        Assert.True( kind.HitTest( shape, new( 0, 50 ), 1, Context ) );
        Assert.True( kind.HitTest( shape with { Style = shape.Style with { Fill = new Rgba( 1, 2, 3 ) } }, new( 50, 50 ), 1, Context ) );
    }

    [Fact]
    public void SidesAndSkewHaveWorkingPropertiesAndGeneratorSpecificHandles( )
    {
        var kind = new PolygonKind( );
        var regular = new PolygonShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 100, 100 ), 0.4f ),
            Style = Session
                .Create( )
                .Tools.StyleFor( Tool.Polygon ),
            Generator = new( PolygonGeneratorKind.Regular, 5 ),
            Vertices = PolygonGeneratorGeometry.Regular( new( 0, 0, 100, 100 ), 5 )
        };

        Assert.Empty( kind.Handles( regular, Context ) );
        var changed = Assert.IsType<PolygonShape>( kind.SetProperty( regular, new( "sides" ), new PropertyValue.Number( 7 ), Context ) );
        Assert.Equal( 7, changed.Generator.Sides );
        Assert.Equal( 7, changed.Vertices.Length );
        var parallel = regular with
        {
            Generator = new( PolygonGeneratorKind.Parallelogram, Skew: 25 ),
            Vertices = PolygonGeneratorGeometry.Generate( new( PolygonGeneratorKind.Parallelogram ), default, new( 100, 100 ) )
        };

        var handle = Assert.Single( kind.Handles( parallel, Context ) );
        Assert.Equal( "skew", handle.Id.Value );
        var skewed = Assert.IsType<PolygonShape>( kind.MoveHandle( parallel, handle.Id, new( 80, 0 ), new( ), Context ) );
        Assert.Equal( 60, skewed.Generator.Skew );
        var originalBottom = parallel
            .Placement.Transform( kind.LocalBounds( parallel, Context ) )
            .Transform( parallel.Vertices[3] );

        var nextBottom = skewed
            .Placement.Transform( kind.LocalBounds( skewed, Context ) )
            .Transform( skewed.Vertices[3] );

        Assert.InRange( (originalBottom - nextBottom).Length, 0, 0.001f );
    }
}
