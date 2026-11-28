using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>Frames use the scenario's injected clock and production Host entry point, including immediate transitions.</summary>
internal sealed class TouchViewDriver
{
    internal TouchViewDriver( bool board = true, AppConfig? config = null, Session? session = null, TouchRuntimeOptions? options = null, UiText? uiText = null )
    {
        Scenario = Scenario.StartCanvas( config, session, uiText: uiText, touch: options ?? new( true ) );
        if ( board )
        {
            Scenario.Command( CommandNames.ToggleWhiteboard );
        }
    }

    internal Scenario Scenario { get; }

    internal InteractionController App => Scenario.App;

    internal long Epoch { get; set; }

    internal void Down( int id, float x, float y = 300, long surface = 42 ) => Change( id, new( x, y ), TouchPhase.Down, 0, surface );

    internal void Up( int id, float x, float y = 300 ) => Change( id, new( x, y ), TouchPhase.Up );

    internal void MoveOne( int id, float x, float y, float excursion ) => Change( id, new( x, y ), TouchPhase.Motion, excursion );

    internal void Move( float left, float right, float y = 300 )
    {
        var now = App.State.Clock.Timestamp;
        Scenario.Send( new TouchFrame( now, 1, Epoch,
            [new( 1, 42, new( left, y ), TouchPhase.Motion, now, MathF.Abs( left - 300 ) ),
                new( 2, 42, new( right, y ), TouchPhase.Motion, now, MathF.Abs( right - 500 ) )], Modifiers.None, true ) );
    }

    internal void Join( )
    {
        Down( 1, 300 );
        Down( 2, 500 );
    }

    private void Change( int id, Point2 point, TouchPhase phase, float excursion = 0, long surface = 42 )
    {
        var now = App.State.Clock.Timestamp;
        Scenario.Send( new TouchFrame( now, 1, Epoch, [new( id, surface, point, phase, now, excursion )], Modifiers.None,
            phase == TouchPhase.Motion ) );
    }
}
