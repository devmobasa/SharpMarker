using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class DaemonShortcutTests
{
    [Fact]
    public void HelpAllowsItsOwnDaemonShortcutToCloseIt( )
    {
        var s = Scenario.Start( )
            .Command( CommandNames.ToggleHelp );
        Assert.Contains( TestSurfaceNames.Help, s.Surfaces );
        s.App.ExecuteShortcut( CommandNames.ToggleHelp );

        Assert.DoesNotContain( TestSurfaceNames.Help, s.Surfaces );
    }

    [Theory]
    [InlineData( "open_command_palette", "enter_rectangle_mode", "Close the command palette first" )]
    [InlineData( "rename_scene", "next_scene", "Close the open panel first" )]
    [InlineData( "toggle_scene_list", "next_scene", "Close Boards and pages first" )]
    [InlineData( "peek_boards", "next_scene", "Close the board peek first" )]
    [InlineData( "toggle_measure", "next_scene", "Close the ruler first" )]
    [InlineData( "pick_screen_color", "next_scene", "Close the colour picker first" )]
    public void OpenPanelsRefuseDaemonShortcutsUntilClosed( string panel, string command, string notice )
    {
        var s = Scenario.Start( )
            .Command( CommandNames.NewScene )
            .Command( CommandNames.PreviousScene )
            .Command( panel );
        var scene = s.Scene.Id;
        var surfaces = s.Surfaces;
        s.App.ExecuteShortcut( command );

        Assert.Equal( Tool.Pen, s.Session.Tools.CurrentTool );
        Assert.Equal( scene, s.Scene.Id );
        Assert.Equal( surfaces, s.Surfaces );
        Assert.Equal( notice, s.App.State.Notices.Text );

        s.Key( TestKeys.Escape );
        s.App.ExecuteShortcut( command );
        if ( command == CommandNames.NextScene )
        {
            Assert.NotEqual( scene, s.Scene.Id );
        }
        else
        {
            Assert.Equal( Tool.Rectangle, s.Session.Tools.CurrentTool );
        }
    }

    [Theory]
    [InlineData( "open_command_palette", "open_command_palette", TestSurfaceNames.Palette )]
    [InlineData( "toggle_scene_list", "toggle_scene_list", TestSurfaceNames.Boards )]
    [InlineData( "toggle_scene_list", "peek_boards", TestSurfaceNames.Boards )]
    [InlineData( "toggle_measure", "toggle_measure", "measure" )]
    [InlineData( "pick_screen_color", "pick_screen_color", TestSurfaceNames.Eyedropper )]
    public void APanelsOwnDaemonShortcutClosesIt( string panel, string command, string surface )
    {
        var s = Scenario.Start( )
            .Command( panel );
        Assert.Contains( surface, s.Surfaces );
        s.App.ExecuteShortcut( command );

        Assert.DoesNotContain( surface, s.Surfaces );
        Assert.Equal( Tool.Pen, s.Session.Tools.CurrentTool );
    }

    [Theory]
    [InlineData( "peek_boards" )]
    [InlineData( "toggle_scene_list" )]
    public void APeeksOwnDaemonShortcutsContinueIntoTheBoardsPanel( string command )
    {
        var s = Scenario.Start( )
            .Command( CommandNames.PeekBoards );
        Assert.Contains( TestSurfaceNames.Peek, s.Surfaces );
        s.App.ExecuteShortcut( command );

        Assert.DoesNotContain( TestSurfaceNames.Peek, s.Surfaces );
        Assert.Contains( TestSurfaceNames.Boards, s.Surfaces );
    }

    [Theory]
    [InlineData( "toggle_radial_menu", Tool.Pen )]
    [InlineData( "enter_rectangle_mode", Tool.Rectangle )]
    public void RadialCommandsCloseTheMenuAndOtherCommandsContinueAsShortcuts( string command, Tool tool )
    {
        var s = Scenario.Start( )
            .Command( CommandNames.ToggleRadialMenu );
        Assert.Contains( TestSurfaceNames.RadialMenu, s.Surfaces );
        s.App.ExecuteShortcut( command );

        Assert.DoesNotContain( TestSurfaceNames.RadialMenu, s.Surfaces );
        Assert.Equal( tool, s.Session.Tools.CurrentTool );
    }

    [Fact]
    public void PenFeelClosesAndForwardsADaemonShortcut( )
    {
        var s = Scenario.Start( size: new( 1920, 1080 ) );
        var chip = s.App
            .Build( )
            .Single( node => node.Key.Owner == "toolbar:pen-feel" ).Bounds.Center;

        s.Press( chip.X, chip.Y )
            .Release( );
        Assert.Contains( "pen-feel", s.Surfaces );
        s.App.ExecuteShortcut( CommandNames.EnterRectangleMode );

        Assert.DoesNotContain( "pen-feel", s.Surfaces );
        Assert.Equal( Tool.Rectangle, s.Session.Tools.CurrentTool );
    }

    [Fact]
    public void ShortcutCaptureAboveThePaletteRefusesThePalettesOwnCommand( )
    {
        var s = Scenario.Start( )
            .Command( CommandNames.OpenCommandPalette )
            .Key( TestKeys.CtrlE );

        Assert.Contains( "shortcut-capture", s.Surfaces );
        var surfaces = s.Surfaces;
        s.App.ExecuteShortcut( CommandNames.OpenCommandPalette );

        Assert.Equal( surfaces, s.Surfaces );
        Assert.Equal( "Close the shortcut editor first", s.App.State.Notices.Text );
    }

    [Theory]
    [InlineData( "open_selection_properties" )]
    [InlineData( "enter_rectangle_mode" )]
    public void PropertiesRefusesDaemonCommandsDuringValueEntry( string command )
    {
        var s = ContextSurfaceTests.TwoRectangles( )
            .Command( CommandNames.SelectAllObjects )
            .Command( CommandNames.OpenSelectionProperties );

        var opacity = s.App
            .Build( )
            .Single( node => node.Key.Owner == "properties:opacity" ).Bounds;

        s.Press( opacity.Left + 12, opacity.Center.Y )
            .Release( )
            .Key( TestKeys.Enter );

        Assert.NotNull( s.App.Router.TextInput );
        var surfaces = s.Surfaces;
        var tool = s.Session.Tools.CurrentTool;
        s.App.ExecuteShortcut( command );

        Assert.Equal( surfaces, s.Surfaces );
        Assert.Equal( tool, s.Session.Tools.CurrentTool );
        Assert.NotNull( s.App.Router.TextInput );
        Assert.Equal( "Close Properties first", s.App.State.Notices.Text );
    }

    [Theory]
    [InlineData( "color", TestSurfaceNames.Picker, "enter_rectangle_mode", "Close the colour picker first" )]
    [InlineData( "font", "fonts", "enter_rectangle_mode", "Close the font picker first" )]
    [InlineData( "font", "fonts", "open_font_picker", "Close the font picker first" )]
    [InlineData( TestSurfaceNames.Sessions, TestSurfaceNames.Sessions, "enter_rectangle_mode", "Close Manage sessions first" )]
    [InlineData( TestSurfaceNames.Sessions, TestSurfaceNames.Sessions, "open_session_panel", "Close Manage sessions first" )]
    [InlineData( TestSurfaceNames.Menu, TestSurfaceNames.Menu, "enter_rectangle_mode", "Close the context menu first" )]
    [InlineData( TestSurfaceNames.Toolbar, TestSurfaceNames.ToolbarPopup, "enter_rectangle_mode", "Close More first" )]
    [InlineData( "rename", "rename", "rename_scene", "Close the open panel first" )]
    public void PanelsWithoutAnOwnToggleRefuseDaemonCommands( string panel, string surface, string command, string notice )
    {
        var s = OpenPanel( panel );
        Assert.Contains( surface, s.Surfaces );
        var surfaces = s.Surfaces;
        var tool = s.Session.Tools.CurrentTool;
        s.App.ExecuteShortcut( command );

        Assert.Equal( surfaces, s.Surfaces );
        Assert.Equal( tool, s.Session.Tools.CurrentTool );
        Assert.Equal( notice, s.App.State.Notices.Text );
    }

    private static Scenario OpenPanel( string panel )
    {
        var s = Scenario.Start( );
        switch ( panel )
        {
            case "color":
                s.App.OpenColorPicker( );

                break;
            case "font":
                s.Command( CommandNames.EnterTextMode )
                    .Command( CommandNames.OpenFontPicker );

                break;
            case "sessions":
                s.Command( CommandNames.OpenSessionPanel );

                break;
            case "menu":
                s.Press( 400, 300, button: MouseButton.Right )
                    .Release( button: MouseButton.Right );

                break;
            case "toolbar":
                s.App.OpenToolbarMenu( "overflow", new( 300, 200, 340, 240 ) );

                break;
            case "rename":
                s.Command( CommandNames.RenameScene );

                break;
        }

        return s;
    }

    [Theory]
    [InlineData( "capture_clipboard_region" )]
    [InlineData( "capture_file_region" )]
    [InlineData( "capture_region_object" )]
    public void ARegionPickRefusesOtherCommandsAndItsOwnDaemonShortcutCancelsIt( string command )
    {
        var s = Scenario.Start( new( ) { Capture = new( ) { RegionReview = false } } );
        s.App.DirectCapture = true;
        s.Command( command );
        Assert.Contains( TestSurfaceNames.RegionPicker, s.Surfaces );
        s.App.ExecuteShortcut( CommandNames.EnterRectangleMode );
        Assert.Contains( TestSurfaceNames.RegionPicker, s.Surfaces );
        Assert.Equal( Tool.Pen, s.Session.Tools.CurrentTool );
        var canceled = s.App.ExecuteShortcut( command );

        Assert.DoesNotContain( TestSurfaceNames.RegionPicker, s.Surfaces );
        Assert.Contains( canceled.Effects.OfType<CancelOperation>( ), cancel =>
            s.Effects.OfType<CaptureBackground>( ).Any( capture => capture.Operation == cancel.Operation ) );
    }

    [Fact]
    public void TypingRefusesAToolCommand( )
    {
        var s = Scenario.Start( )
            .Command( CommandNames.EnterTextMode )
            .Press( 400, 300 )
            .Release( )
            .Text( "hello" );
        Assert.Equal( "hello", s.App.Router.TextInput!.Text );
        var notice = s.App.State.Notices.Text;
        s.App.ExecuteShortcut( CommandNames.EnterRectangleMode );
        Assert.Equal( Tool.Text, s.Session.Tools.CurrentTool );
        Assert.Equal( "hello", s.App.Router.TextInput!.Text );
        Assert.Equal( notice, s.App.State.Notices.Text );
    }
}
