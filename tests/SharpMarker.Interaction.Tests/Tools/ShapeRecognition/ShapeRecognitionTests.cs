using System.Text.Json;
using SharpMarker.Domain;

namespace SharpMarker.Interaction.Tests;

public sealed class ShapeRecognitionTests
{
    public static IEnumerable<object[]> ReferenceStrokes( )
    {
        using var fixture = JsonDocument.Parse( File.ReadAllBytes( Path.Combine( AppContext.BaseDirectory, "Fixtures/ShapePen/reference.json" ) ) );
        var strokes = fixture.RootElement.GetProperty( "strokes" );
        foreach ( var item in fixture
                     .RootElement.GetProperty( "cases" )
                     .EnumerateArray( ) )
        {
            var points = strokes[item
                    .GetProperty( "stroke" )
                    .GetInt32( )]
                .EnumerateArray( )
                .Select( point => new Point2( point[0]
                    .GetSingle( ), point[1]
                    .GetSingle( ) ) )
                .ToArray( );

            yield return
            [
                item
                    .GetProperty( "test" )
                    .GetString( )!,
                item
                    .GetProperty( "level" )
                    .GetInt32( ),
                item
                    .GetProperty( "kind" )
                    .GetString( )!,
                points
            ];
        }
    }

    [Theory]
    [MemberData( nameof( ReferenceStrokes ) )]
    public void EveryNonGridReferenceStrokeKeepsItsVerdict( string source, int sensitivity, string expected, Point2[] points )
    {
        var ink = new StrokeShape
        {
            Id = ShapeId.New( ),
            Style = ToolSettings
                .Create( 3 )
                .StyleFor( Tool.Pen ),
            Placement = default,
            Points = [.. points]
        };

        var shape = ShapeRecognizer.Recognize( points, ink, sensitivity );
        var actual = shape switch
        {
            LineShape => "Line",
            EllipseShape => "Ellipse",
            RectangleShape => "Rectangle",
            PolygonShape => "Triangle",
            _ => "Ink"
        };

        Assert.True( actual == expected, source + " at " + sensitivity + ": expected " + expected + ", actual " + actual );
    }
}
