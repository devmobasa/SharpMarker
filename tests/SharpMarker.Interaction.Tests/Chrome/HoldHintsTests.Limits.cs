using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class HoldHintsTests
{
    [Fact]
    public void BoardSearchKeepsToolbarHintsHiddenButAllowsBoardNumbers( )
    {
        var s = Scenario.Start( ).Command( CommandNames.ToggleSceneList );
        s.Text( s.App.State.Session.Document.ActiveBoard.Name );
        Modifier( s, ControlLeft, Modifiers.Ctrl );
        s.Advance( 500 );
        Assert.False( HasCaptions( s ) );
        Modifier( s, ShiftLeft, Modifiers.Ctrl | Modifiers.Shift );
        s.Advance( 500 );
        Assert.Contains( s.App.Build( ), node => node.Key.Owner == "hold-board-slot:panel" && node.Payload is ChipVisual { Label: "1" } );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void BoardSlotsAlsoAppearOnThePeekAndFloatingBadge( bool peek )
    {
        var config = new AppConfig { Overlay = new( ) { FloatingBadgeAlways = true } };
        var s = Scenario.Start( config: config );
        if ( peek )
        {
            s.Key( TestKeys.F3 ).Advance( 250 );
        }

        Modifier( s, ControlLeft, Modifiers.Ctrl );
        Modifier( s, ShiftLeft, Modifiers.Ctrl | Modifiers.Shift );
        s.Advance( 500 );
        Assert.Contains( s.App.Build( ), node => node.Key.Owner.StartsWith( "hold-board-slot:", StringComparison.Ordinal ) &&
            node.Payload is ChipVisual { Label: "1" } );
    }

    [Theory]
    [InlineData( CommandNames.TogglePresenterMode )]
    [InlineData( CommandNames.ToggleFocusMode )]
    [InlineData( CommandNames.TogglePassthrough )]
    public void ChromeModesKeepHintsHidden( string command )
    {
        var s = Scenario.Start( );
        s.App.PassthroughSupported = true;
        s.Command( command );
        Modifier( s, ControlLeft, Modifiers.Ctrl );
        s.Advance( 500 );
        Assert.False( HasCaptions( s ) );
    }

    [Fact]
    public void TheSettingAndTextEditingPreventHints( )
    {
        var config = new AppConfig { Overlay = new( ) { HoldHints = false } };
        var off = Scenario.Start( config: config );
        Modifier( off, ControlLeft, Modifiers.Ctrl );
        off.Advance( 500 );
        Assert.False( HasCaptions( off ) );
        var typing = Scenario.Start( ).Command( CommandNames.EnterTextMode ).Press( 200, 240 ).Release( ).Text( "draft" );
        Modifier( typing, ControlLeft, Modifiers.Ctrl );
        typing.Advance( 500 );
        Assert.False( HasCaptions( typing ) );
    }
}
