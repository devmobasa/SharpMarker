using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Rendering.Painters;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>
/// Chrome repainted every frame makes no native wrapper it made the frame before: an icon's tint is kept for its colour, and the laser's ink
/// builds each stroke's path once for its glow and its core.
/// </summary>
public sealed class ChromeChurnTests
{
    private const int WarmupPaints = 5;

    private const int MeasuredPaints = 30;

    private const int InkStrokes = 4;

    [Fact]
    public void RepaintingAnIconKeepsItsTint( )
    {
        var icon = new DisplayNode( new( NodeLayer.Chrome, "icon", 0 ), new( 20, 20, 58, 58 ), NodeSpace.Screen,
            new WidgetVisual( WidgetKind.Button, "Icon" ) { IconKey = CommandIds.ToolPen } );

        var bytes = PaintedBytes( icon );

        Assert.Equal( 0, bytes );
    }

    /// <summary>The ink's strokes are built once a paint, for both layers: one builder and one path a stroke, about 200 bytes.</summary>
    [Fact]
    public void RepaintingTheLaserInkBuildsEachStrokeOnce( )
    {
        var ink = new PresentationVisual( PresentationKind.LaserInk, new( 100, 150 ), 3, 1 )
        {
            Ink = [.. Enumerable.Range( 0, InkStrokes ).Select( Stroke )],
            InkColor = new Rgba( 255, 41, 31 ),
            InkWidth = 6
        };

        var node = new DisplayNode( new( NodeLayer.Presentation, LaserInkValues.Kind, 0 ), new( 80, 80, 320, 220 ), NodeSpace.Screen, ink );
        var once = PaintedBytes( node with { Payload = ink with { Ink = [Stroke( 0 )] } } );
        var several = PaintedBytes( node );

        var perStroke = (several - once) / (( long ) MeasuredPaints * (InkStrokes - 1));
        Assert.True( perStroke < OnePathBytes, $"Each further stroke allocated {perStroke} bytes a paint." );
    }

    /// <summary>One stroke's builder and path for a paint; building it again for the core doubles it.</summary>
    private const long OnePathBytes = 300;

    private static ImmutableArray<Point2> Stroke( int index ) => [new( 100, 120 + index * 20 ), new( 200, 125 + index * 20 ), new( 300, 120 + index * 20 )];

    private static long PaintedBytes( DisplayNode node )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var painter = new ChromePainter( text );
        using var target = ComposerTests.Target( );
        using var canvas = new SKCanvas( target );
        for ( var index = 0; index < WarmupPaints; index++ )
        {
            painter.Paint( canvas, node );
        }

        return AllocationMeasurement.Minimum( ( ) =>
        {
            for ( var index = 0; index < MeasuredPaints; index++ )
            {
                painter.Paint( canvas, node );
            }
        } );
    }
}
