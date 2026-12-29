using System.Collections.Immutable;
using System.Diagnostics;
using SkiaSharp;
using Wayscriber.Domain;
using Wayscriber.TestSupport;

namespace Wayscriber.Rendering.Tests;

[Collection( "Rendering frame budgets" )]
public sealed class PageSwitchBudgetTests
{
    private const string TransitionNode = "page-transition";

    private const int LargeWidth = 3840;

    private const int LargeHeight = 2160;

    private const int StrokesPerPage = 200;

    private const int MeasuredSwitches = 7;

    private const int FramesPerSwitch = 8;

    // Measured 1.8 to 2; 5 to 9 when the motion painted both pages itself.
    private const double MostPagesPainted = 3;

    // Measured 5 to 8 ms; blending two resampled pages took over 90 ms for a fade.
    private const double MostCopyMilliseconds = 16;

    private static readonly Backdrop Board = Backdrop.Of( BoardLook.Solid( new( 250, 250, 245 ) ), new InheritBackground( ) );

    /// <summary>
    /// A switch between two full pages on a 4K output. Its first frame paints the page opened, which any switch has to, and beyond that only
    /// copies pixels; painting both pages for the motion as well took five times the page and more. Each frame after it only copies.
    /// </summary>
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    [Trait( "Category", "Performance" )]
    public void ASwitchPaintsOnlyThePageOpened( bool fade )
    {
        FrameBudget.AssertFits( ( ) => MeasureSwitches( fade ) );
    }

    private static FrameBudgetRound MeasureSwitches( bool fade )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var target = new SKBitmap( LargeWidth, LargeHeight, SKColorType.Bgra8888, SKAlphaType.Premul );
        var view = new Viewport( new( LargeWidth, LargeHeight ) );
        var left = Scene.Create( "Left" ) with { Shapes = ManyStrokes( 1 ) };
        var opened = Scene.Create( "Opened" ) with { Shapes = ManyStrokes( 2 ) };
        var whole = new List<double>( );
        var first = new List<double>( );
        var later = new List<double>( );

        double Time( ImmutableArray<DisplayNode> nodes, bool forceFull = false )
        {
            var started = Stopwatch.GetTimestamp( );
            composer.Render( target, nodes, view, forceFull: forceFull );

            return Stopwatch.GetElapsedTime( started ).TotalMilliseconds;
        }

        for ( var round = 0; round < MeasuredSwitches; round++ )
        {
            Time( Nodes( left ) );
            whole.Add( Time( Nodes( left ), forceFull: true ) );
            for ( var step = 0; step < FramesPerSwitch; step++ )
            {
                var progress = step / ( float ) FramesPerSwitch;
                var frame = Nodes( opened, Motion( left, opened, view, fade, progress ) );
                (step == 0 ? first : later).Add( Time( frame ) );
            }

            (left, opened) = (opened, left);
        }

        var ratio = Median( first ) / Median( whole );

        return new( ratio < MostPagesPainted && Median( later ) < MostCopyMilliseconds,
            $"first frame {Median( first ):F1} ms, {ratio:F2} times a page painted whole, budget < {MostPagesPainted}; " +
            $"later frames {Median( later ):F1} ms, budget < {MostCopyMilliseconds} ms" );
    }

    private static ImmutableArray<DisplayNode> Nodes( Scene page, DisplayNode? motion = null ) =>
        ComposerTests.Frame( page.Shapes, motion, backdrop: Board );

    private static DisplayNode Motion( Scene left, Scene opened, Viewport view, bool fade, float progress )
    {
        var visual = new PageTransitionVisual( left, Board, view, opened, Board, view, progress, 1, fade );

        return new( new( NodeLayer.Presentation, TransitionNode, 0 ), new( 0, 0, view.Size.Width, view.Size.Height ), NodeSpace.Screen, visual );
    }

    private static double Median( List<double> times ) => times
        .Order( )
        .ElementAt( times.Count / 2 );

    private static ImmutableArray<Shape> ManyStrokes( int seed )
    {
        var random = new Random( seed );

        return
        [
            .. Enumerable
                .Range( 0, StrokesPerPage )
                .Select( _ => new Point2( random.Next( LargeWidth ), random.Next( LargeHeight ) ) )
                .Select( from => RedactedShapes.Stroke( from, new( from.X + 400, from.Y + 80 ), RedactedShapes.Dark ) )
        ];
    }
}
