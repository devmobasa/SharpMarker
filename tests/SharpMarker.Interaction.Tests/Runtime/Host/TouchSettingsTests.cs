using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class TouchSettingsTests
{
    [Theory]
    [InlineData( FingerDrawing.Always, false )]
    [InlineData( FingerDrawing.UnlessPenNearby, false )]
    [InlineData( FingerDrawing.Never, false )]
    [InlineData( FingerDrawing.Always, true )]
    [InlineData( FingerDrawing.UnlessPenNearby, true )]
    [InlineData( FingerDrawing.Never, true )]
    public void PersistedModesChooseDrawingOrViewMovement( FingerDrawing mode, bool gestures )
    {
        var scenario = Start( mode, gestures );
        Send( scenario, 1, 1, 300, TouchPhase.Down );
        Send( scenario, 1, 1, 340, TouchPhase.Motion );
        Send( scenario, 1, 1, 340, TouchPhase.Up );

        Assert.Equal( mode == FingerDrawing.Never ? 0 : 1, scenario.Scene.Shapes.Length );
        Assert.Equal( mode == FingerDrawing.Never && gestures ? new Vector2( -40, 0 ) : default, scenario.App.State.Viewport.Offset );
        Assert.False( scenario.App.HasGesture );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void ReloadChangesGesturesAndFingerPolicyOnlyAtTheNextSequence( bool initiallyEnabled )
    {
        var scenario = Start( FingerDrawing.Never, initiallyEnabled );
        Send( scenario, 1, 1, 300, TouchPhase.Down );
        var next = scenario.App.State.Config with { Touch = new( ) { FingerDrawing = FingerDrawing.Never, Gestures = !initiallyEnabled } };
        scenario.App.ApplyConfiguration( next );
        Send( scenario, 1, 1, 340, TouchPhase.Motion );
        Send( scenario, 1, 1, 340, TouchPhase.Up );
        var first = initiallyEnabled ? new Vector2( -40, 0 ) : default;
        Assert.Equal( first, scenario.App.State.Viewport.Offset );

        Send( scenario, 2, 1, 300, TouchPhase.Down );
        Send( scenario, 2, 1, 340, TouchPhase.Motion );
        Send( scenario, 2, 1, 340, TouchPhase.Up );
        Assert.Equal( new Vector2( -40, 0 ), scenario.App.State.Viewport.Offset );
        Assert.Empty( scenario.Scene.Shapes );
    }

    [Theory]
    [InlineData( 2 )]
    [InlineData( 3 )]
    public void ReloadKeepsTapChoicesUntilEveryFingerLifts( int fingers )
    {
        var scenario = Start( FingerDrawing.Never, true );
        scenario.Press( 100, 150 ).Move( 150, 150 ).Release( );
        if ( fingers == 3 )
        {
            scenario.Command( CommandNames.Undo );
        }

        var old = scenario.App.State.Config;
        scenario.App.ApplyConfiguration( old with { Touch = old.Touch with { ThreeFingerTapRedo = true } } );
        Send( scenario, 1, 1, 300, TouchPhase.Down );
        scenario.App.ApplyConfiguration( old with { Touch = old.Touch with { TwoFingerTapUndo = false, ThreeFingerTapRedo = false } } );
        FinishTap( scenario, 1, fingers );
        Assert.Equal( fingers == 2 ? 0 : 1, scenario.Scene.Shapes.Length );

        if ( fingers == 2 )
        {
            scenario.Command( CommandNames.Redo );
        }
        else
        {
            scenario.Command( CommandNames.Undo );
        }

        Send( scenario, 2, 1, 300, TouchPhase.Down );
        FinishTap( scenario, 2, fingers );
        Assert.Equal( fingers == 2 ? 1 : 0, scenario.Scene.Shapes.Length );
    }

    [Fact]
    public void ReloadEnablesFingerDrawingAfterTheCurrentViewMoveEnds( )
    {
        var scenario = Start( FingerDrawing.Never, true );
        Send( scenario, 1, 1, 300, TouchPhase.Down );
        var config = scenario.App.State.Config;
        scenario.App.ApplyConfiguration( config with { Touch = config.Touch with { FingerDrawing = FingerDrawing.Always } } );
        Send( scenario, 1, 1, 340, TouchPhase.Motion );
        Send( scenario, 1, 1, 340, TouchPhase.Up );
        Assert.Equal( new Vector2( -40, 0 ), scenario.App.State.Viewport.Offset );
        Assert.Empty( scenario.Scene.Shapes );

        Send( scenario, 2, 1, 300, TouchPhase.Down );
        Send( scenario, 2, 1, 340, TouchPhase.Motion );
        Send( scenario, 2, 1, 340, TouchPhase.Up );
        Assert.Equal( new Vector2( -40, 0 ), scenario.App.State.Viewport.Offset );
        Assert.Single( scenario.Scene.Shapes );
    }

    [Fact]
    public void NeverWithGesturesOffStillClicksChromeWithoutDrawing( )
    {
        var config = Scenario.StillToolbar( ) with { Touch = new( ) { FingerDrawing = FingerDrawing.Never, Gestures = false } };
        var scenario = Scenario.Start( config );
        var button = scenario.App.Build( ).First( node => node.Key.Owner == "toolbar:tool.line" );
        var point = button.Bounds.Center;
        Send( scenario, 1, 1, point.X, TouchPhase.Down, point.Y );
        Send( scenario, 1, 1, point.X, TouchPhase.Up, point.Y );
        Assert.Equal( Tool.Line, scenario.Session.Tools.CurrentTool );

        Send( scenario, 2, 1, 300, TouchPhase.Down );
        Send( scenario, 2, 1, 340, TouchPhase.Motion );
        Send( scenario, 2, 1, 340, TouchPhase.Up );
        Assert.Empty( scenario.Scene.Shapes );
        Assert.False( scenario.App.HasGesture );
        Assert.False( scenario.App.Router.ButtonsHeld );
    }

    private static Scenario Start( FingerDrawing mode, bool gestures )
    {
        var scenario = Scenario.StartCanvas( new( ) { Touch = new( ) { FingerDrawing = mode, Gestures = gestures } } );
        scenario.Command( CommandNames.ToggleWhiteboard );

        return scenario;
    }

    private static void FinishTap( Scenario scenario, long sequence, int fingers )
    {
        for ( var id = 2; id <= fingers; id++ )
        {
            Send( scenario, sequence, id, 300 + id * 50, TouchPhase.Down );
        }

        for ( var id = 1; id <= fingers; id++ )
        {
            Send( scenario, sequence, id, id == 1 ? 300 : 300 + id * 50, TouchPhase.Up );
        }
    }

    private static void Send( Scenario scenario, long sequence, int id, float x, TouchPhase phase, float y = 300 )
    {
        var now = scenario.App.State.Clock.Timestamp;
        scenario.Send( new TouchFrame( now, sequence, 0, [new( id, 42, new( x, y ), phase, now, phase == TouchPhase.Motion ? 40 : 0 )],
            Modifiers.None, true ) );
    }
}
