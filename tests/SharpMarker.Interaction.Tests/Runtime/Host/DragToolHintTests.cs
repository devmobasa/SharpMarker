using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class DragToolHintTests
{
    [Fact]
    public void TheBadgeFollowsAPointerThatMovesOverTheCanvasWithTheModifierHeld( )
    {
        var s = Scenario
            .Start( Scenario.StillToolbar( ), size: new( 1280, 800 ) )
            .Move( 600, 450, Modifiers.Ctrl );

        var before = s.App.Build( ).First( node => node.Key.Owner == "drag-tool:badge" ).Bounds;
        Assert.True( s.App.Handle( new PointerMoved( 0, new( 640, 470 ), PointerButtons.None, Modifiers.Ctrl ) ).RequestsFrame );
        Assert.NotEqual( before, s.App.Build( ).First( node => node.Key.Owner == "drag-tool:badge" ).Bounds );
    }

    [Theory]
    [InlineData( InputHudKeyCodes.ControlLeft, InputHudKeyCodes.ControlRight, Modifiers.Ctrl )]
    [InlineData( InputHudKeyCodes.ShiftRight, InputHudKeyCodes.ShiftLeft, Modifiers.Shift )]
    public void CancelingTheLastModifierHoldClearsTheDragToolHint( uint first, uint last, Modifiers modifier )
    {
        var s = Scenario
            .Start( Scenario.StillToolbar( ), size: new( 1280, 800 ) )
            .Move( 600, 450 )
            .Send( new KeyEvent( 0, ( KeyCode ) first, "", true, false, modifier ) )
            .Send( new KeyEvent( 0, ( KeyCode ) last, "", true, false, modifier ) );

        Assert.Contains( s.App.Build( ), node => node.Key.Owner == "drag-tool:badge" );
        s.Send( new KeyHoldCanceled( 0, ( KeyCode ) first ) );
        Assert.Contains( s.App.Build( ), node => node.Key.Owner == "drag-tool:badge" );

        s.Send( new KeyHoldCanceled( 0, ( KeyCode ) last ) );
        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner == "drag-tool:badge" );
        Assert.Empty( s.Scene.Shapes );
    }

    [Theory]
    [InlineData( InputHudKeyCodes.AltLeft, Modifiers.Alt )]
    [InlineData( InputHudKeyCodes.SuperRight, Modifiers.Super )]
    public void CancelingAModifierThatHidesTheHintKeepsTheOtherModifiers( uint key, Modifiers modifier )
    {
        var s = Scenario
            .Start( Scenario.StillToolbar( ), size: new( 1280, 800 ) )
            .Move( 600, 450, Modifiers.Ctrl )
            .Send( new KeyEvent( 0, ( KeyCode ) key, "", true, false, Modifiers.Ctrl | modifier ) );

        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner == "drag-tool:badge" );
        s.Send( new KeyHoldCanceled( 0, ( KeyCode ) key ) );
        Assert.Contains( s.App.Build( ), node => node.Key.Owner == "drag-tool:badge" );
    }
}
