using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>Drawing, undoing and redoing on one page cost the same however much the session's other pages hold.</summary>
public sealed class SessionScaleTests( ITestOutputHelper output )
{
    [Theory]
    [InlineData( "draw" )]
    [InlineData( "undo" )]
    [InlineData( "redo" )]
    public void AnEditCostsTheSameBesideALargePage( string edit )
    {
        var small = Measure( edit, 10 );
        var large = Measure( edit, 10_000 );
        output.WriteLine( $"{edit}: {small} bytes beside 10 strokes, {large} beside 10,000" );

        Assert.True( large <= small + 65_536, $"{edit}: {small} bytes beside 10 strokes, {large} beside 10,000" );
    }

    private static long Measure( string edit, int shapes )
    {
        var session = Session
            .Create( )
            .WithPages( [LargeSessions.Page( "Drawn", 5 ), LargeSessions.Page( "Large", shapes )] );

        var app = new InteractionController( new AppConfig { Toolbar = new( ) { Visible = false } }, new ManualTimeProvider( ), new TestTextLayout( ),
            new( 800, 600 ), session );

        app.Execute( CommandNames.EnterPenMode );
        Draw( app, 0 );
        Draw( app, 1 );
        if ( edit != "draw" )
        {
            Draw( app, 2 );
            app.Execute( CommandNames.Undo );
        }

        if ( edit == "undo" )
        {
            app.Execute( CommandNames.Redo );
        }

        var before = GC.GetAllocatedBytesForCurrentThread( );
        Perform( app, edit );

        var allocated = GC.GetAllocatedBytesForCurrentThread( ) - before;
        Assert.Equal( edit == "undo" ? 7 : 8, app.State.Scene.Shapes.Length );

        return allocated;
    }

    private static void Perform( InteractionController app, string edit )
    {
        if ( edit == "draw" )
        {
            Draw( app, 2 );
        }
        else
        {
            app.Execute( edit == "undo" ? CommandNames.Undo : CommandNames.Redo );
        }
    }

    private static void Draw( InteractionController app, int index )
    {
        var start = new Point2( 100 + index * 40, 100 );
        app.Handle( new PointerButton( 100_000 + index * 100, start, MouseButton.Left, true, Modifiers.None ) );
        app.Handle( new PointerMoved( 100_010 + index * 100, start + new Vector2( 20, 30 ), PointerButtons.Left, Modifiers.None ) );
        app.Handle( new PointerButton( 100_020 + index * 100, start + new Vector2( 20, 30 ), MouseButton.Left, false, Modifiers.None ) );
    }
}
