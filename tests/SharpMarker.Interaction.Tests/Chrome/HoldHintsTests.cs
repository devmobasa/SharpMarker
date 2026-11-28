using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class HoldHintsTests
{
    private const KeyCode ControlLeft = ( KeyCode ) 0xffe3;

    private const KeyCode ShiftLeft = ( KeyCode ) 0xffe1;

    [Fact]
    public void ControlAloneShowsCaptionsAtHalfASecondWithoutSavingTheSetting( )
    {
        var s = Scenario.Start( config: Scenario.StillToolbar( ) );
        var before = s.App.State.Config;
        Modifier( s, ControlLeft, Modifiers.Ctrl );
        s.Advance( 499 );
        Assert.False( HasCaptions( s ) );
        s.Advance( 1 );
        Assert.True( HasCaptions( s ) );
        Assert.Same( before, s.App.State.Config );
        Modifier( s, ControlLeft, Modifiers.None, false );
        Assert.False( HasCaptions( s ) );
    }

    [Theory]
    [InlineData( "press" )]
    [InlineData( "key" )]
    [InlineData( "scroll" )]
    [InlineData( "move" )]
    [InlineData( "focus" )]
    public void InputCancelsHintsImmediatelyAndDoesNotRearmWhileControlStaysDown( string input )
    {
        var s = Scenario.Start( );
        Modifier( s, ControlLeft, Modifiers.Ctrl );
        s.Advance( 500 );
        Assert.True( HasCaptions( s ) );
        switch ( input )
        {
            case "press":
                s.Press( 200, 220, Modifiers.Ctrl );

                break;
            case "key":
                s.Key( TestKeys.CtrlK );

                break;
            case "scroll":
                s.Send( new Scrolled( 0, new( 200, 220 ), ScrollAxis.Vertical, 1, ScrollSource.Wheel, Modifiers.Ctrl ) );

                break;
            case "move":
                s.Move( 200, 220, Modifiers.Ctrl );

                break;
            default:
                s.Send( new FocusChanged( 0, true, false, false ) );

                break;
        }

        Assert.False( HasCaptions( s ) );
        s.Advance( 1000 );
        Assert.False( HasCaptions( s ) );
    }

    [Fact]
    public void AControlDragStillDrawsTheConfiguredRectangle( )
    {
        var s = Scenario.Start( );
        Modifier( s, ControlLeft, Modifiers.Ctrl );
        s.Advance( 500 ).Press( 200, 220, Modifiers.Ctrl ).Move( 300, 320, Modifiers.Ctrl ).Release( Modifiers.Ctrl );
        Assert.IsType<RectangleShape>( Assert.Single( s.Scene.Shapes ) );
        Assert.False( HasCaptions( s ) );
    }

    [Fact]
    public void ControlShiftShowsBoardSlotChipsAndStopsOnRelease( )
    {
        var s = Scenario.Start( ).Command( CommandNames.ToggleSceneList );
        Modifier( s, ControlLeft, Modifiers.Ctrl );
        Modifier( s, ShiftLeft, Modifiers.Ctrl | Modifiers.Shift );
        s.Advance( 500 );
        Assert.Contains( s.App.Build( ), node => node.Key.Owner.StartsWith( "hold-board-slot:", StringComparison.Ordinal ) &&
            node.Payload is ChipVisual { Label: "1" } );
        Modifier( s, ShiftLeft, Modifiers.Ctrl, false );
        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner.StartsWith( "hold-board-slot:", StringComparison.Ordinal ) );
    }

    private static void Modifier( Scenario s, KeyCode key, Modifiers modifiers, bool pressed = true ) =>
        s.Send( new KeyEvent( s.App.State.Clock.Timestamp, key, "", pressed, false, modifiers ) );

    private static bool HasCaptions( Scenario s ) => s.App.Build( )
        .Any( node => node.Key.Owner.StartsWith( "toolbar:", StringComparison.Ordinal ) && node.Payload is WidgetVisual { Shortcut: not null } );
}
