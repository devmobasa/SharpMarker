using System.Collections.Immutable;
using System.Diagnostics;
using SkiaSharp;
using Wayscriber.Domain;
using Wayscriber.TestSupport;

namespace Wayscriber.Rendering.Tests;

[Collection( "Rendering frame budgets" )]
public sealed class MovingFilterBudgetTests
{
    private const int LargeWidth = 3840;

    private const int LargeHeight = 2160;

    private const int MeasuredDrags = 15;

    // Measured 0.67 to 0.90 after direct pixel reads cut drop time; 1 and more when both filter at full scale.
    private const double MostOfADrop = 0.95;

    /// <summary>
    /// A frame of a drag beneath a blur over most of a 4K output takes less time than the frame that drops the shape, which repaints the same
    /// shapes and filters at full scale, as every frame of the drag once did.
    /// </summary>
    [Fact]
    [Trait( "Category", "Performance" )]
    public void ADragBeneathALargeBlurFiltersFewPixels( )
    {
        FrameBudget.AssertFits( MeasureDrags );
    }

    private static FrameBudgetRound MeasureDrags( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var target = new SKBitmap( LargeWidth, LargeHeight, SKColorType.Bgra8888, SKAlphaType.Premul );
        var view = new Viewport( new( LargeWidth, LargeHeight ) );
        var blur = RedactionPaintingTests.Shape( RedactionMode.Blur ) with
        {
            Placement = new( new( LargeWidth * 0.1f, LargeHeight * 0.1f ), 0 ),
            Area = new( RedactionAreaKind.Rectangle, new( LargeWidth * 0.8f, LargeHeight * 0.8f ) )
        };

        ImmutableArray<Shape> shapes = [RedactedShapes.Box( new( LargeWidth / 2, LargeHeight / 2 ), new( 60, 40 ), RedactedShapes.Dark ), blur];
        var drags = new List<double>( );
        var drops = new List<double>( );

        double Time( ShapePreviewVisual? preview )
        {
            var started = Stopwatch.GetTimestamp( );
            composer.Render( target, ComposerTests.Frame( shapes, preview: preview ), view );

            return Stopwatch.GetElapsedTime( started ).TotalMilliseconds;
        }

        Time( null );
        for ( var index = 0; index < MeasuredDrags; index++ )
        {
            var by = new Vector2( 10, 5 );
            drags.Add( Time( new MoveVisual( new HashSet<ShapeId> { shapes[0].Id }, by, null ) ) );
            shapes = shapes.SetItem( 0, MovingFilterTests.Moved( shapes[0], by ) );
            drops.Add( Time( null ) );
        }

        var ratio = Median( drags ) / Median( drops );

        return new( ratio < MostOfADrop, $"a drag frame {Median( drags ):F1} ms, a drop {Median( drops ):F1} ms, ratio {ratio:F2}, budget < {MostOfADrop}" );
    }

    private static double Median( List<double> times ) => times
        .Order( )
        .ElementAt( times.Count / 2 );
}
