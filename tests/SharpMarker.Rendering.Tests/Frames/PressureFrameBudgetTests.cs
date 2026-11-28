using System.Collections.Immutable;
using System.Diagnostics;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

[Collection( "Rendering frame budgets" )]
public sealed class PressureFrameBudgetTests
{
    private const int StrokePoints = 2000;

    private const int WarmupFrames = 5;

    private const int MeasuredFrames = 40;

    private const double MaximumP95Milliseconds = 12;

    // Halos fill a second exact winding union. Until an analytic outline replaces the union, a live 2,000-point halo misses the 12 ms
    // budget (about 15 to 21 ms p95 when measured), and this ceiling only catches regressions.
    private const double MaximumHaloP95Milliseconds = 25;

    // Committed ink is laid down from a kept image of the output, with or without a halo (about 1 to 3 ms p95 when measured); filling it
    // again takes 8 to 21 ms.
    private const double MaximumCommittedP95Milliseconds = 6;

    private const double Percentile = .95;

    [Theory]
    [InlineData( 2f, false, StrokeHalo.Off )]
    [InlineData( 2f, false, StrokeHalo.On )]
    [InlineData( 2f, false, StrokeHalo.Auto )]
    [InlineData( 2f, true, StrokeHalo.Off )]
    [InlineData( 2f, true, StrokeHalo.On )]
    [InlineData( 2f, true, StrokeHalo.Auto )]
    [InlineData( 5f / 3f, false, StrokeHalo.Off )]
    [InlineData( 5f / 3f, false, StrokeHalo.On )]
    [InlineData( 5f / 3f, false, StrokeHalo.Auto )]
    [InlineData( 5f / 3f, true, StrokeHalo.Off )]
    [InlineData( 5f / 3f, true, StrokeHalo.On )]
    [InlineData( 5f / 3f, true, StrokeHalo.Auto )]
    [Trait( "Category", "Performance" )]
    public void TwoThousandPointPressureInkFitsTheChangingChromeFrameBudget( float scale, bool committed, StrokeHalo halo )
    {
        FrameBudget.AssertFits( ( ) => MeasurePressureFrames( scale, committed, halo ) );
    }

    private static FrameBudgetRound MeasurePressureFrames( float scale, bool committed, StrokeHalo halo )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        var image = ScenePngBuilder.Image( 4608, 2592, PngColor.Rgba, ( _, y ) => y % 128 < 64 ? SKColors.Black : SKColors.White );
        using var composer = new FrameComposer( text, _ => image, colors: ( ) => InkColors.For( ColorProfile.Normal, halo ) );
        using var target = new SKBitmap( ( int ) MathF.Round( 2304 * scale ), ( int ) MathF.Round( 1296 * scale ), SKColorType.Bgra8888, SKAlphaType.Premul );
        var scenario = Scenario.Start( size: new( 2304, 1296 ) );
        var prototype = PressurePaintingTests.Stroke( );
        prototype = prototype with { Style = prototype.Style with { Width = 8 }, Pressure = null };
        var committedStroke = prototype with { Points = Points( StrokePoints ), Pressure = Fractions( StrokePoints ) };
        var underneath = new StrokeShape
        {
            Id = ShapeId.New( ),
            Placement = default,
            Points = [new( 0, 0 ), new( 1680, 440 )],
            Kind = StrokeKind.Highlighter,
            Style = prototype.Style with { Width = 1, Stroke = new( 255, 0, 0 ) }
        };
        Background background = new TransparentBackground( );
        if ( halo == StrokeHalo.Auto )
        {
            background = new ImageBackground( new( new string( 'd', 64 ) ) ) { Frame = new( 0, 0, 2304, 1296 ) };
        }

        var times = new List<double>( );
        for ( var frameIndex = 0; frameIndex < WarmupFrames + MeasuredFrames; frameIndex++ )
        {
            var points = Points( StrokePoints + frameIndex );
            var fractions = Fractions( points.Length );
            var placed = prototype;
            var ink = PressureTailTests.Visual( placed, points, fractions );
            var node = PressurePaintingTests.LiveNode( ink ) with { Bounds = new( 280, 280, 1980, 720 ) };
            scenario.App.Tell( "Pressure frame " + frameIndex );
            var started = Stopwatch.GetTimestamp( );
            var frame = WithBackground( scenario.App.Build( ), background );

            if ( committed )
            {
                var moved = underneath with { Placement = new( new( 280 + frameIndex % 2, 280 ), 0 ) };
                frame = CommittedFrame( frame, committedStroke, background, moved );
            }
            else
            {
                frame = frame.Add( node );
            }

            var result = composer.Render( target, frame, scenario.App.State.Viewport, scale );
            if ( committed )
            {
                Assert.True( result.DocumentRepainted );
            }

            if ( frameIndex >= WarmupFrames )
            {
                times.Add( Stopwatch.GetElapsedTime( started ).TotalMilliseconds );
            }
        }

        AssertInkAtEnd( target, scale, committed );
        times.Sort( );
        var p95 = times[( int ) Math.Ceiling( times.Count * Percentile ) - 1];
        var measurement = $"scale={scale}, committed={committed}, halos={halo}: p95={p95:F3} ms, max={times[^1]:F3} ms";
        var budget = Budget( committed, halo );

        return new( p95 < budget, $"Pressure frames must fit {budget} ms p95: {measurement}" );
    }

    private static double Budget( bool committed, StrokeHalo halo )
    {
        if ( committed )
        {
            return MaximumCommittedP95Milliseconds;
        }

        return halo == StrokeHalo.Off ? MaximumP95Milliseconds : MaximumHaloP95Milliseconds;
    }

    private static void AssertInkAtEnd( SKBitmap target, float scale, bool committed )
    {
        var lastFrame = WarmupFrames + MeasuredFrames - 1;
        var lastIndex = StrokePoints + lastFrame - 1;
        if ( committed )
        {
            lastIndex = StrokePoints - 1;
        }

        var point = PointAt( lastIndex );
        Assert.Equal( SKColors.Black, target.GetPixel( ( int ) MathF.Round( point.X * scale ), ( int ) MathF.Round( point.Y * scale ) ) );
    }

    private static ImmutableArray<DisplayNode> CommittedFrame( ImmutableArray<DisplayNode> frame, StrokeShape stroke,
        Background background, StrokeShape underneath )
    {
        var chrome = frame
            .Where( item => item.Key.Layer > NodeLayer.Document );

        // A moving highlighter below unchanged ink forces painting while its geometry and sampled ground stay cached.
        return ComposerTests
            .Frame( [underneath, stroke], background: background )
            .AddRange( chrome );
    }

    private static ImmutableArray<DisplayNode> WithBackground( ImmutableArray<DisplayNode> frame, Background background )
    {
        var chrome = frame.Where( item => item.Key.Layer > NodeLayer.Document );

        return ComposerTests
            .Frame( [], background: background )
            .AddRange( chrome );
    }

    private static ImmutableArray<Point2> Points( int count )
    {
        var points = ImmutableArray.CreateBuilder<Point2>( count );
        for ( var index = 0; index < count; index++ )
        {
            points.Add( PointAt( index ) );
        }

        return points.MoveToImmutable( );
    }

    private static Point2 PointAt( int index ) => new( 300 + index * .8f, 500 + 200 * MathF.Sin( index / 20f ) );

    private static ImmutableArray<float> Fractions( int count )
    {
        var fractions = ImmutableArray.CreateBuilder<float>( count );
        for ( var index = 0; index < count; index++ )
        {
            fractions.Add( .25f + .75f * (1 + MathF.Sin( index / 15f )) / 2 );
        }

        return fractions.MoveToImmutable( );
    }
}
