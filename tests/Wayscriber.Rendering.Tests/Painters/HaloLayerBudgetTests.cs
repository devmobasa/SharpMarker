using System.Diagnostics;
using SkiaSharp;
using Wayscriber.Config;
using Wayscriber.Domain;
using Wayscriber.Rendering.Painters;

namespace Wayscriber.Rendering.Tests;

[Collection( "Rendering frame budgets" )]
public sealed class HaloLayerBudgetTests
{
    private const int BudgetShapes = 50;

    private const int Columns = 10;

    private const int Spacing = 120;

    private const int WarmupPaints = 3;

    private const int MeasuredPaints = 9;

    /// <summary>
    /// How many times as long a page may take with halos as without. It measured 10 times with layers as large as their shapes, 20 to 23 times
    /// for pressure ink, whose layers start at the output's origin, and 330 to 1,700 times with layers as large as the output. Both pages are
    /// timed in the same round, so a busy machine slows both.
    /// </summary>
    private const double MostTimes = 60;

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    [Trait( "Category", "Performance" )]
    public void HalosOfSmallTranslucentShapesCostNoOutputSizedLayers( bool pressure ) => FrameBudget.AssertFits( ( ) => Measure( pressure ) );

    private static FrameBudgetRound Measure( bool pressure )
    {
        using var output = SKSurface.Create( new SKImageInfo( 3840, 2160, SKColorType.Bgra8888, SKAlphaType.Premul ) );
        var document = PressureRasterTests.Document( [.. Enumerable.Range( 0, BudgetShapes ).Select( index => Small( index, pressure ) )] );

        var bare = MedianPaint( output, document, StrokeHalo.Off );
        var rimmed = MedianPaint( output, document, StrokeHalo.On );

        return new( rimmed < bare * MostTimes, $"{BudgetShapes} halos: median={rimmed:F2} ms, without halos={bare:F2} ms, at most {MostTimes} times" );
    }

    private static double MedianPaint( SKSurface output, DocumentVisual document, StrokeHalo halo )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );

        // Without kept images, pressure ink is filled directly, as on a canvas that is not the composer's.
        using var painter = new ShapePainter( text, budgets: new( PressureRasters: 0 ) ) { Colors = InkColors.For( ColorProfile.Normal, halo ) };
        var view = new Viewport( new( 1920, 1080 ) );
        var times = new List<double>( );
        for ( var index = 0; index < WarmupPaints + MeasuredPaints; index++ )
        {
            var started = Stopwatch.GetTimestamp( );
            painter.PaintDocument( output.Canvas, document, view, scale: 2 );
            output.Canvas.Flush( );
            if ( index >= WarmupPaints )
            {
                times.Add( Stopwatch.GetElapsedTime( started ).TotalMilliseconds );
            }
        }

        times.Sort( );

        return times[times.Count / 2];
    }

    private static Shape Small( int index, bool pressure )
    {
        var at = new Point2( 40 + index % Columns * Spacing, 40 + index / Columns * Spacing );
        if ( pressure )
        {
            var stroke = PressurePaintingTests.Stroke( );

            return stroke with
            {
                Id = ShapeId.New( ),
                Placement = new( at, 0 ),
                Points = [new( 0, 0 ), new( 30, 20 ), new( 60, 0 )],
                Pressure = [0.4f, 1, 0.6f],
                Style = stroke.Style with { Width = 8, Opacity = 0.5f }
            };
        }

        var box = ComposerTests.Box( at.X, at.Y );

        return box with { Style = box.Style with { Fill = new Rgba( 80, 140, 160, 120 ) } };
    }
}
