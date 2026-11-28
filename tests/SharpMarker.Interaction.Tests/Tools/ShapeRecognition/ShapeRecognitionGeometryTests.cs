using System.Text.Json;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class ShapeRecognitionGeometryTests
{
    [Theory]
    [InlineData( 0, false )]
    [InlineData( 1, false )]
    [InlineData( 2, false )]
    [InlineData( 3, true )]
    [InlineData( 4, true )]
    public void ASingleSCurveUsesChordToleranceButIsNotARepeatedOscillation( int sensitivity, bool line )
    {
        var points = Enumerable
            .Range( 0, 151 )
            .Select( index => new Point2( index * 2, ( float ) (30 * Math.Sin( index * Math.Tau / 150 )) ) )
            .ToArray( );

        var result = Recognize( points, sensitivity );
        if ( line )
        {
            var shape = Assert.IsType<LineShape>( result );
            Assert.Equal( new Point2( 0, 0 ), shape.Start );
            Assert.Equal( new Point2( 300, 0 ), shape.End );
        }
        else
        {
            Assert.Null( result );
        }
    }

    [Theory]
    [InlineData( 82, false )]
    [InlineData( 70, true )]
    public void RightAndDenseStaircaseTrianglesKeepTheirTrueCornersWithinTwoPixels( int stroke, bool staircase )
    {
        using var fixture = JsonDocument.Parse( File.ReadAllBytes( Path.Combine( AppContext.BaseDirectory, "Fixtures/ShapePen/reference.json" ) ) );
        Point2[] expected = staircase
            ? Enumerable
                .Range( 0, 3 )
                .Select( index => new Point2( ( float ) (200 + 80 * Math.Cos( .3 + index * Math.Tau / 3 )),
                    ( float ) (200 + 80 * Math.Sin( .3 + index * Math.Tau / 3 )) ) )
                .ToArray( )
            : [new( 100, 100 ), new( 100, 260 ), new( 300, 260 )];

        var triangle = Assert.IsType<PolygonShape>( Recognize( Points( fixture
            .RootElement.GetProperty( "strokes" )[stroke] ), 0 ) );

        var actual = triangle
            .Vertices.Select( point => point + new Vector2( triangle.Placement.Origin.X, triangle.Placement.Origin.Y ) )
            .ToArray( );

        Assert.Equal( 3, actual.Length );
        foreach ( var corner in expected )
        {
            Assert.True( actual.Min( point => (point - corner).Length ) <= 2, $"Triangle {stroke}: corner {corner}" );
        }
    }

    [Fact]
    public void ALongGentlyBowedLineUsesTheDocumentedChordTolerance( )
    {
        var points = Enumerable
            .Range( 0, 101 )
            .Select( index => new Point2( index * 4, ( float ) (10 * Math.Sin( index * Math.PI / 100 )) ) )
            .ToArray( );

        var line = Assert.IsType<LineShape>( Recognize( points, 0 ) );
        Assert.Equal( new Point2( 0, 0 ), line.Start );
        Assert.Equal( new Point2( 400, 0 ), line.End );
    }

    [Fact]
    public void ReferenceTrianglesKeepTheirDrawnCornersAndLevelledEdges( )
    {
        using var fixture = JsonDocument.Parse( File.ReadAllBytes( Path.Combine( AppContext.BaseDirectory, "Fixtures/ShapePen/reference.json" ) ) );
        var strokes = fixture.RootElement.GetProperty( "strokes" );
        Point2[][] templates =
        [
            [new( 200, 120 ), new( 270, 241 ), new( 130, 241 )],
            [new( 100, 100 ), new( 100, 260 ), new( 300, 260 )],
            [new( 100, 250 ), new( 400, 250 ), new( 180, 170 )],
            [new( 100, 100 ), new( 130, 300 ), new( 160, 100 )]
        ];

        foreach ( var index in Enumerable
                     .Range( 74, 24 )
                     .Prepend( 8 ) )
        {
            var triangle = Assert.IsType<PolygonShape>( Recognize( Points( strokes[index] ), 2 ) );
            var expected = index == 8 ? templates[0] : templates[(index - 74) / 6];
            var actual = triangle
                .Vertices.Select( point => point + new Vector2( triangle.Placement.Origin.X, triangle.Placement.Origin.Y ) )
                .ToArray( );

            Assert.Equal( 3, actual.Length );
            foreach ( var corner in expected )
            {
                Assert.True( actual.Min( point => (point - corner).Length ) <= (index == 8 ? 3 : 5), $"Triangle {index}: {corner}" );
            }
        }

        var levelled = Assert.IsType<PolygonShape>( Recognize( Points( strokes[26] ), 2 ) );
        var corners = levelled
            .Vertices.Select( point => point + new Vector2( levelled.Placement.Origin.X, levelled.Placement.Origin.Y ) )
            .ToArray( );

        var top = corners.MinBy( point => (point - new Point2( 102, 100 )).Length );
        var left = corners.MinBy( point => (point - new Point2( 99, 260 )).Length );
        var right = corners.MinBy( point => (point - new Point2( 300, 264 )).Length );
        Assert.Equal( top.X, left.X );
        Assert.Equal( left.Y, right.Y );
    }

    [Theory]
    [InlineData( 71, 38, 122, 401, 256 )]
    [InlineData( 72, 567, 226, 850, 395 )]
    [InlineData( 73, 206, 343, 492, 485 )]
    public void QuickRectangleBoundsStayInsideTheDrawnExtremes( int index, float left, float top, float right, float bottom )
    {
        using var fixture = JsonDocument.Parse( File.ReadAllBytes( Path.Combine( AppContext.BaseDirectory, "Fixtures/ShapePen/reference.json" ) ) );
        var rectangle = Assert.IsType<RectangleShape>( Recognize( Points( fixture
            .RootElement.GetProperty( "strokes" )[index] ), 3 ) );

        var origin = rectangle.Placement.Origin;
        Assert.InRange( origin.X, left - 2, right );
        Assert.InRange( origin.Y, top - 2, bottom );
        Assert.InRange( origin.X + rectangle.Size.Width, origin.X, right + 2 );
        Assert.InRange( origin.Y + rectangle.Size.Height, origin.Y, bottom + 2 );
        Assert.Equal( 0, rectangle.Placement.Rotation );
    }

    [Theory]
    [InlineData( 0 )]
    [InlineData( 1 )]
    [InlineData( 2 )]
    [InlineData( 3 )]
    [InlineData( 4 )]
    public void AWavyUnderlineStaysInkAtEverySensitivity( int sensitivity )
    {
        var points = Enumerable
            .Range( 0, 161 )
            .Select( index => new Point2( index * 2, ( float ) (12 * Math.Sin( index * 2 * Math.Tau / 80 )) ) )
            .ToArray( );

        Assert.Null( Recognize( points, sensitivity ) );
    }

    [Fact]
    public void RoughLineNeedsHighSensitivityAndLevelsItsEndpoint( )
    {
        using var fixture = Geometry( );
        var expected = fixture.RootElement.GetProperty( "line" );
        var points = Points( expected.GetProperty( "points" ) );
        Assert.Null( Recognize( points, 0 ) );
        var line = Assert.IsType<LineShape>( Recognize( points, 4 ) );
        Assert.Equal( Points( expected.GetProperty( "start" ), single: true )[0], line.Start );
        Assert.Equal( Points( expected.GetProperty( "end" ), single: true )[0], line.End );
    }

    [Fact]
    public void RoughRectangleKeepsItsIntendedCorners( )
    {
        using var fixture = Geometry( );
        var expected = fixture.RootElement.GetProperty( "rectangle" );
        var points = Points( expected.GetProperty( "points" ) );
        var rectangle = Assert.IsType<RectangleShape>( Recognize( points, 3 ) );
        Assert.InRange( rectangle.Placement.Origin.X, 5, 15 );
        Assert.InRange( rectangle.Placement.Origin.Y, 5, 15 );
        Assert.InRange( rectangle.Placement.Origin.X + rectangle.Size.Width, 105, 115 );
        Assert.InRange( rectangle.Placement.Origin.Y + rectangle.Size.Height, 85, 95 );
        Assert.Equal( 0, rectangle.Placement.Rotation );
    }

    [Theory]
    [InlineData( 60, 60, 0, 0, 96 )]
    [InlineData( 90, 50, 3, 2, 96 )]
    [InlineData( 90, 50, 3, 2, 360 )]
    [InlineData( 60, 60, 4, 2, 96 )]
    public void OverlappingOvalPreviewKeepsItsCentreAndRadii( int rx, int ry, int sensitivity, int wobble, int samples )
    {
        foreach ( var direction in new[] { -1, 1 } )
        {
            foreach ( var start in new[] { 0d, 1.3 } )
            {
                var points = Enumerable
                    .Range( 0, samples * 3 / 2 + 1 )
                    .Select( index =>
                    {
                        var angle = start + direction * index * Math.Tau / samples;
                        var ripple = wobble * Math.Sin( angle * 7 );

                        return new Point2( ( float ) Math.Round( 200 + (rx + ripple) * Math.Cos( angle ) ),
                            ( float ) Math.Round( 200 + (ry + ripple) * Math.Sin( angle ) ) );
                    } )
                    .ToArray( );

                for ( var count = samples + 1; count <= points.Length; count++ )
                {
                    var ellipse = Assert.IsType<EllipseShape>( Recognize( points[..count], sensitivity ) );
                    Assert.InRange( ellipse.Placement.Origin.X + ellipse.Size.Width / 2, 197, 203 );
                    Assert.InRange( ellipse.Placement.Origin.Y + ellipse.Size.Height / 2, 197, 203 );
                    Assert.InRange( ellipse.Size.Width / 2, rx - 3, rx + 3 );
                    Assert.InRange( ellipse.Size.Height / 2, ry - 3, ry + 3 );
                }
            }
        }
    }

    [Theory]
    [InlineData( 0 )]
    [InlineData( 1 )]
    [InlineData( 2 )]
    [InlineData( 3 )]
    [InlineData( 4 )]
    public void HandwritingAndSquigglesStayInk( int sensitivity )
    {
        Point2[] handwriting =
        [
            new( 0, 40 ), new( 0, 0 ), new( 0, 25 ), new( 12, 10 ), new( 24, 25 ),
            new( 24, 40 ), new( 36, 35 ), new( 44, 15 ), new( 55, 40 ), new( 68, 20 ), new( 80, 40 )
        ];

        var squiggle = Enumerable
            .Range( 0, 161 )
            .Select( index => new Point2( index * 2, ( float ) (20 * Math.Sin( index / 5d ) + 8 * Math.Sin( index / 2d )) ) )
            .ToArray( );

        Assert.Null( Recognize( handwriting, sensitivity ) );
        Assert.Null( Recognize( squiggle, sensitivity ) );
    }

    [Theory]
    [InlineData( 1f )]
    [InlineData( 4f )]
    public void ShortScreenLineRecognitionDoesNotDependOnDocumentZoom( float zoom )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ToggleWhiteboard )
            .Key( TestKeys.S );

        while ( s.App.State.Viewport.Zoom < zoom )
        {
            s.Command( CommandNames.ZoomIn );
        }

        s
            .Press( 200, 300 )
            .Move( 240, 300 );

        var visual = Assert.Single( s
            .App.Build( )
            .Select( node => node.Payload )
            .OfType<RecognizedShapeVisual>( ) );

        var line = Assert.IsType<LineShape>( visual.Shape );
        Assert.Equal( new Point2( 200, 300 ), s.App.State.Viewport.ToScreen( line.Placement.Origin + new Vector2( line.Start.X, line.Start.Y ) ) );
        var end = s.App.State.Viewport.ToScreen( line.Placement.Origin + new Vector2( line.End.X, line.End.Y ) );
        Assert.InRange( end.X, 239.999f, 240.001f );
        Assert.InRange( end.Y, 299.999f, 300.001f );
    }

    private static JsonDocument Geometry( ) =>
        JsonDocument.Parse( File.ReadAllBytes( Path.Combine( AppContext.BaseDirectory, "Fixtures/ShapePen/geometry.json" ) ) );

    private static Point2[] Points( JsonElement points, bool single = false ) => single
        ?
        [
            new( points[0]
                .GetSingle( ), points[1]
                .GetSingle( ) )
        ]
        : points
            .EnumerateArray( )
            .Select( point => new Point2( point[0]
                .GetSingle( ), point[1]
                .GetSingle( ) ) )
            .ToArray( );

    private static Shape? Recognize( Point2[] points, int sensitivity ) => ShapeRecognizer.Recognize( points, new StrokeShape
    {
        Id = ShapeId.New( ),
        Placement = default,
        Style = ToolSettings
            .Create( )
            .StyleFor( Tool.Pen ),
        Points = [.. points]
    }, sensitivity );
}
