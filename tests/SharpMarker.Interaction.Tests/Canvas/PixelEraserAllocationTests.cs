using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class PixelEraserAllocationTests( ITestOutputHelper output )
{
    // Architecture §9: every motion cuts ink, yet the work is the spatial query plus the touched stroke, never the scene; with either brush.
    [Theory]
    [InlineData( false, false )]
    [InlineData( true, false )]
    [InlineData( false, true )]
    [InlineData( true, true )]
    public void OneHundredCuttingMotionsHaveSceneIndependentAllocation( bool frames, bool rectangle )
    {
        var (smallBytes, smallPieces) = Measure( 10, frames, rectangle );
        var (largeBytes, largePieces) = Measure( 10_000, frames, rectangle );
        output.WriteLine( $"frames={frames}, rectangle={rectangle}: {smallBytes} bytes at 10 shapes; {largeBytes} at 10,000" );
        output.WriteLine( $"{largePieces} pieces after 100 motions" );

        Assert.Equal( smallPieces, largePieces );
        // The square sweeps wider across the zigzag's diagonal moves, so a few neighbouring gaps join.
        Assert.True( largePieces > (rectangle ? 90 : 100), $"{largePieces} pieces: every motion must cut the ink" );
        Assert.True( largeBytes < (frames ? 2_000_000 : 1_000_000), $"{largeBytes} bytes for 100 motions" );
        Assert.True( largeBytes <= smallBytes + (frames ? 65_536 : 32_768), $"{smallBytes} bytes at 10 shapes; {largeBytes} at 10,000" );
    }

    private static (long Bytes, int Pieces) Measure( int count, bool frames, bool rectangle )
    {
        var session = Session.Create( );
        var pen = session.Tools.StyleFor( Tool.Pen );
        var target = new StrokeShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 10, 300 ), 0 ),
            Style = pen with { Width = 2 },
            Points =
            [
                .. Enumerable
                    .Range( 0, 75 )
                    .Select( index => new Point2( index * 13, index % 2 * 4 ) )
            ]
        };

        var far = Enumerable
            .Range( 1, count - 1 )
            .Select( index => ( Shape ) new StrokeShape
            {
                Id = ShapeId.New( ),
                Placement = new( new( 20_000 + index % 100 * 60, 20_000 + index / 100 * 60 ), 0 ),
                Style = pen,
                Points = [new( 0, 0 ), new( 20, 10 ), new( 40, 0 )]
            } );

        session = session with { Document = session.Document with { Scenes = [session.Document.Scenes[0] with { Shapes = [target, .. far] }] } };
        var app = new InteractionController( new AppConfig( ), new ManualTimeProvider( ), new TestTextLayout( ), new( 1000, 600 ), session );
        app.Execute( rectangle ? CommandNames.EraserShapeRectangle : CommandNames.EraserModePixel );
        app.Execute( CommandNames.SetDrawingThickness, 4f );

        // A 4 px zigzag brush crosses the 2 px polyline on every motion, cutting a 6-7 px gap and leaving a new piece each time.
        var inputs = Enumerable
            .Range( 0, 108 )
            .Select( index => new PointerMoved( index, new( 20 + index * 8.5f, index % 2 == 0 ? 280 : 320 ), PointerButtons.Left, Modifiers.None ) )
            .ToArray( );

        app.Handle( new PointerButton( 0, inputs[0].Position, MouseButton.Left, true, Modifiers.None ) );
        foreach ( var input in inputs.Take( 8 ) )
        {
            Step( app, input, frames );
        }

        var before = GC.GetAllocatedBytesForCurrentThread( );
        foreach ( var input in inputs.Skip( 8 ) )
        {
            Step( app, input, frames );
        }

        var bytes = GC.GetAllocatedBytesForCurrentThread( ) - before;
        var preview = app
            .Build( )
            .Select( node => node.Payload )
            .OfType<DocumentVisual>( )
            .Single( ).Preview;

        var pieces = Assert
            .IsType<StrokeEraseVisual>( preview )
            .Pieces[target.Id].Length;

        return (bytes, pieces);
    }

    private static void Step( InteractionController app, PointerMoved input, bool frames )
    {
        app.Handle( input );
        if ( frames )
        {
            app.Build( );
        }
    }
}
