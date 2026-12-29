using System.Collections.Immutable;
using System.Diagnostics;
using SkiaSharp;
using Wayscriber.Domain;

namespace Wayscriber.Rendering.Tests;

[Collection( "Rendering frame budgets" )]
public sealed class AppendedShapeBudgetTests
{
    private const int DenseStrokes = 1500;

    private const int MeasuredFrames = 9;

    /// <summary>
    /// How much of the time of a full repaint a lift of the pen over a dense page may take. Both are timed in the same round, so a busy machine
    /// slows both.
    /// </summary>
    private const double MostOfFullRepaint = 0.5;

    [Fact]
    [Trait( "Category", "Performance" )]
    public void ALiftOfThePenOverADensePageCostsAFractionOfAFullRepaint( ) => FrameBudget.AssertFits( MeasureDensePage );

    private static FrameBudgetRound MeasureDensePage( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var target = new SKBitmap( 3840, 2160, SKColorType.Bgra8888, SKAlphaType.Premul );
        var view = new Viewport( new( 1920, 1080 ) );
        var shapes = AppendedShapeTests.Dense( DenseStrokes, 1920, 1080 );
        composer.Render( target, ComposerTests.Frame( shapes ), view, 2 );

        var full = new List<double>( );
        var lift = new List<double>( );
        for ( var index = 0; index < MeasuredFrames; index++ )
        {
            full.Add( Time( composer, target, shapes, view, forceFull: true ) );
            shapes = shapes.Add( AppendedShapeTests.Short( 200 + index * 100, 500 ) );
            lift.Add( Time( composer, target, shapes, view, forceFull: false ) );
        }

        full.Sort( );
        lift.Sort( );
        var (whole, one) = (full[MeasuredFrames / 2], lift[MeasuredFrames / 2]);

        return new( one < whole * MostOfFullRepaint, $"{DenseStrokes} strokes: a lift={one:F2} ms, a full repaint={whole:F2} ms" );
    }

    private static double Time( FrameComposer composer, SKBitmap target, ImmutableArray<Shape> shapes, Viewport view, bool forceFull )
    {
        var frame = ComposerTests.Frame( shapes );
        var started = Stopwatch.GetTimestamp( );
        composer.Render( target, frame, view, 2, forceFull );

        return Stopwatch.GetElapsedTime( started ).TotalMilliseconds;
    }
}
