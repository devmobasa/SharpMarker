using System.Collections.Immutable;
using System.Diagnostics;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

public sealed class PressureEditMeasurements( ITestOutputHelper output )
{
    private const int Width = 2304;

    private const int Height = 1296;

    private const int Scale = 2;

    private const int Columns = 23;

    private const int Rows = 25;

    private const int GridSteps = 60;

    private const int StrokeWidth = 6;

    private const int StartX = 340;

    private const int Moves = 320;

    private const int MarginY = 1150;

    private const int InkY = 335;

    private const int Warmups = 10;

    private const int Cycles = 60;

    private const int P95Rank = 57;

    private const int ColumnSpacing = 98;

    private const int RowSpacing = 43;

    private const float StrokeLength = 100;

    private const float Amplitude = 28;

    private const float StepsPerRadian = 9.55f;

    private const float PressureStepsPerRadian = 13;

    private const float MeanPressure = .6f;

    private const float PressureAmplitude = .3f;

    private readonly record struct Sample( double Milliseconds, long Allocated, float Document, float Output, CacheUsage Cache );

    [Fact]
    [Trait( "Category", "Measurement" )]
    public void RenderEdits( )
    {
        // Keep the order fixed across builds so the same case always runs first under tiered compilation.
        Measure( PressureEditDamageTests.FractionalOffset, MarginY );
        Measure( PressureEditDamageTests.FractionalOffset, InkY );
        Measure( default, MarginY );
        Measure( default, InkY );
    }

    private void Measure( Vector2 offset, int y )
    {
        var view = new Viewport( new( Width, Height ) ) { Offset = offset };
        var scenario = Scenario.StartCanvas( session: Seed( view ), size: view.Size );

        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var target = new SKBitmap( Width * Scale, Height * Scale, SKColorType.Bgra8888, SKAlphaType.Premul );

        var release = new Sample[Cycles];
        var undo = new Sample[Cycles];
        var redo = new Sample[Cycles];

        Render( Rows * Columns );

        for ( var cycle = -Warmups; cycle < Cycles; cycle++ )
        {
            Draw( scenario, y );
            Render( Rows * Columns );

            scenario.Send( new PointerButton( Moves + 2, new( StartX + Moves, y ), MouseButton.Left, false, Modifiers.None ) { Pressure = 0 } );

            var index = Math.Max( cycle, 0 );
            release[index] = Render( Rows * Columns + 1 );

            var stroke = Assert.IsType<StrokeShape>( scenario.Scene.Shapes[^1] );
            Assert.NotNull( stroke.Pressure );

            scenario.Command( CommandNames.Undo );
            undo[index] = Render( Rows * Columns );

            scenario.Command( CommandNames.Redo );
            redo[index] = Render( Rows * Columns + 1 );

            scenario.Command( CommandNames.Undo );
            Render( Rows * Columns );
        }

        output.WriteLine( $"Offset ({offset.X}, {offset.Y}), y = {y}" );
        Report( "release", release );
        Report( "undo", undo );
        Report( "redo", redo );

        Sample Render( int count )
        {
            Assert.Equal( count, scenario.Scene.Shapes.Length );
            Assert.Equal( offset, scenario.App.State.Viewport.Offset );

            var nodes = scenario.App.Build( );
            var viewport = scenario.App.State.Viewport;

            var before = GC.GetAllocatedBytesForCurrentThread( );
            var start = Stopwatch.GetTimestamp( );
            var result = composer.Render( target, nodes, viewport, Scale );
            var elapsed = Stopwatch.GetElapsedTime( start );
            var allocated = GC.GetAllocatedBytesForCurrentThread( ) - before;

            var cache = composer.CacheUsage.PressureRasters;

            return new( elapsed.TotalMilliseconds, allocated, Coverage( result.DocumentRegions ), Coverage( result.Regions ), cache );
        }
    }

    private void Report( string name, Sample[] samples )
    {
        Array.Sort( samples, ( a, b ) => a.Milliseconds.CompareTo( b.Milliseconds ) );
        var median = (samples[Cycles / 2 - 1].Milliseconds + samples[Cycles / 2].Milliseconds) / 2;
        var p95 = samples[P95Rank - 1].Milliseconds;
        var cache = samples[0].Cache;
        Assert.All( samples, sample => Assert.Equal( cache, sample.Cache ) );

        var document = samples.Max( sample => sample.Document );
        var frame = samples.Max( sample => sample.Output );
        var allocated = samples.Average( sample => sample.Allocated );

        output.WriteLine( $"{name} {median:F3}/{p95:F3} ms, doc {document:P3}, output {frame:P3}, {cache.Entries}/{cache.Bytes} B, mean {allocated:F0} B" );
    }

    private static float Coverage( ImmutableArray<Rect2> regions )
    {
        using var union = new SKRegion( );
        foreach ( var box in regions )
        {
            union.Op( ( int ) box.Left, ( int ) box.Top, ( int ) box.Right, ( int ) box.Bottom, SKRegionOperation.Union );
        }

        var pixels = 0;
        using var rectangles = union.CreateRectIterator( );
        while ( rectangles.Next( out var rectangle ) )
        {
            pixels += rectangle.Width * rectangle.Height;
        }

        return ( float ) pixels / (Width * Height * Scale * Scale);
    }

    private static void Draw( Scenario scenario, int y )
    {
        scenario.Send( new PointerButton( 1, new( StartX, y ), MouseButton.Left, true, Modifiers.None ) { Pressure = .4f } );

        for ( var i = 1; i <= Moves; i++ )
        {
            scenario.Send( new PointerMoved( i + 1, new( StartX + i, y ), PointerButtons.Left, Modifiers.None ) { Pressure = Pressure( i ) } );
        }
    }

    private static float Pressure( int index ) => MeanPressure + PressureAmplitude * MathF.Sin( index / PressureStepsPerRadian );

    private static Session Seed( Viewport view )
    {
        var session = Session.Create( start: BoardId.Blackboard );
        var prototype = PressurePaintingTests.Stroke( );
        var shapes = ImmutableArray.CreateBuilder<Shape>( Rows * Columns );
        for ( var row = 0; row < Rows; row++ )
        {
            for ( var column = 0; column < Columns; column++ )
            {
                var origin = view.ToScene( new( 10 + ColumnSpacing * column, 25 + RowSpacing * row ) );

                shapes.Add( prototype with
                {
                    Id = ShapeId.New( ),
                    Placement = new( origin, 0 ),
                    Points = [.. Enumerable.Range( 0, GridSteps + 1 ).Select( GridPoint )],
                    Pressure = [.. Enumerable.Range( 0, GridSteps + 1 ).Select( Pressure )],
                    Style = prototype.Style with { Width = StrokeWidth, Stroke = new( 255, 255, 255 ) }
                } );
            }
        }

        var document = session.Document;
        var page = document.Active with { Shapes = shapes.MoveToImmutable( ) };

        return session with
        {
            Document = document with { Scenes = document.Scenes.Replace( document.Active, page ) },
            PageOffsets = session.PageOffsets.SetItem( page.Id, view.Offset )
        };
    }

    private static Point2 GridPoint( int i ) => new( StrokeLength * i / GridSteps, Amplitude * MathF.Sin( i / StepsPerRadian ) );
}
