using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class PresentationPeekTests
{
    public static IEnumerable<object[]> CommandsAndRoutes( ) => new[] { "toggle_quick_help", "toggle_floating_badge", "toggle_zoom_chip", "duplicate_board" }
        .SelectMany( command =>
        new[] { false, true }.SelectMany( keyboard => new[] { "pending", "held", "latched", "pressed" }.SelectMany( stage =>
            (keyboard ? new[] { 0, 1, 3 } : [0]).Select( repeats => new object[] { command, keyboard, stage, repeats } ) ) ) );

    [Theory]
    [MemberData( nameof( CommandsAndRoutes ) )]
    public void PeekKeepsItsChoiceAndInputUntilItEnds( string command, bool keyboard, string stage, int repeats )
    {
        var config = Scenario.StillToolbar( );
        var id = new CommandCatalog( config, UiText.English.Commands, UiText.English.Drag ).Get( command ).Id;

        var s = Scenario
            .Start( config with { Keybindings = config.Keybindings.SetItem( id, ["Ctrl+Alt+J"] ) } )
            .Command( CommandNames.ToggleWhiteboard )
            .Command( CommandNames.NewScene );

        if ( stage == "latched" )
        {
            s.Command( CommandNames.PeekBoards );
        }
        else
        {
            s.Key( TestKeys.F3 );
        }

        if ( stage != "pending" )
        {
            s
                .Advance( 460 )
                .Key( TestKeys.Left );
        }

        if ( stage == "pressed" )
        {
            var strip = s
                .App.Build( )
                .First( node => node.Key.Owner == "peek:strip" ).Bounds;

            s.Press( strip.Left + 2, strip.Top + 2 );
        }

        var peek = s.App.State.Surfaces.Items.Single( surface => surface.Id.Value == TestSurfaceNames.Peek );
        var session = s.Session;
        var capture = s.App.Router.Captured;
        var toggle = command is CommandNames.ToggleFloatingBadge or CommandNames.ToggleZoomChip;
        var visible = Shown( s, command );
        Assert.Equal( toggle, s.App.Availability( command )
            .Available );

        for ( var index = 0; index <= repeats; index++ )
        {
            if ( keyboard )
            {
                s.Key( TestKeys.CtrlAltJ, repeat: index > 0 );
            }
            else
            {
                s.Command( command );
            }

            Assert.Same( session, s.Session );
            Assert.Same( peek, s.App.State.Surfaces.Items.Single( surface => surface.Id.Value == TestSurfaceNames.Peek ) );
            Assert.Equal( capture, s.App.Router.Captured );
            Assert.Equal( !keyboard && toggle ? !visible : visible, Shown( s, command ) );
            Assert.DoesNotContain( TestSurfaceNames.Help, s.Surfaces );
        }

        if ( keyboard )
        {
            s.Key( TestKeys.CtrlAltJ, pressed: false );
        }

        if ( stage == "pressed" )
        {
            s.Release( );
        }

        if ( stage == "pending" )
        {
            s
                .Advance( 460 )
                .Key( TestKeys.Left );
        }

        s.Key( stage == "latched" ? TestKeys.Enter : TestKeys.F3, pressed: stage == "latched" );
        Assert.DoesNotContain( TestSurfaceNames.Peek, s.Surfaces );
        Assert.Equal( "Page 1", s.Scene.Name );
        Assert.Equal( BoardId.Whiteboard, s.Scene.Board );
    }

    [Fact]
    public void PeekAndQuickHelpHaveSeparateDefaultsAndBothSurviveReload( )
    {
        var s = Scenario.Start( );
        Assert.Equal( "F3", Assert.Single( s.App.Commands.Bindings( s.App.Commands.Get( CommandNames.PeekBoards )
                .Id ) )
            .Display );

        Assert.Equal( "Shift+F1", Assert.Single( s.App.Commands.Bindings( s.App.Commands.Get( CommandNames.ToggleQuickHelp )
                .Id ) )
            .Display );

        Assert.Empty( s.App.Commands.BindingIssues );
        s
            .Key( TestKeys.F3 )
            .Advance( 460 )
            .Key( TestKeys.ShiftF1 );

        Assert.Contains( TestSurfaceNames.Peek, s.Surfaces );
        Assert.DoesNotContain( TestSurfaceNames.Help, s.Surfaces );
        s
            .Key( TestKeys.F3, pressed: false )
            .Key( TestKeys.ShiftF1 );

        Assert.Contains( TestSurfaceNames.Help, s.Surfaces );
        s.Key( TestKeys.Escape );
        s.App.ApplyConfiguration( new AppConfig( ) );
        s
            .Key( TestKeys.F3 )
            .Advance( 100 )
            .Key( TestKeys.F3, pressed: false );

        Assert.Contains( TestSurfaceNames.Boards, s.Surfaces );
    }

    /// <summary>What the toggle under test shows: the zoom pill for its own command, the floating badge for every other.</summary>
    private static bool Shown( Scenario s, string command ) =>
        command == CommandNames.ToggleZoomChip ? s.App.State.ZoomPillVisible : s.App.State.FloatingBadgeVisible;
}
