using SharpMarker.Config;
using SharpMarker.Services.Shortcuts;

namespace SharpMarker.Services.Tests;

/// <summary>Which Hyprland binds take an overlay shortcut first, how their keys map to overlay chords, and which binds are Wayscriber's own.</summary>
public sealed class HyprlandKeyConflictsTests
{
    private static HyprlandBind[] Fixture( ) => [.. HyprlandBinds.Parse( HyprlandBindsFixture.Json ).Binds];

    private static HyprlandBind Bind( HyprlandModifiers modifiers, string key ) =>
        new( ) { Modifiers = modifiers, Key = key, Dispatcher = "exec", Arg = "true" };

    [Fact]
    public void TheFixtureParsesWithEveryFieldTheRulesRead( )
    {
        var binds = Fixture( );

        Assert.Equal( 17, binds.Length );
        Assert.Equal( HyprlandModifiers.Ctrl | HyprlandModifiers.Alt, binds[1].Modifiers );
        Assert.Equal( "DELETE", binds[1].Key );
        Assert.Equal( "Close all windows", binds[1].Action );
        Assert.Equal( "__lua 21", binds[1].Command );
        Assert.Equal( "killactive", binds[0].Action );
        Assert.Equal( "exec notify-send undo", binds[4].Action );
        Assert.True( binds[7].Release );
        Assert.True( binds[16].Universal );
        Assert.False( binds[6].Universal );
        Assert.Equal( "resize", binds[6].Submap );
    }

    [Fact]
    public void OnlyConsumingBindsOutsideSubmapsTakeKeysFirst( )
    {
        var binds = Fixture( );

        Assert.True( binds[1].TakesKeyFirst );
        Assert.True( binds[7].TakesKeyFirst );
        Assert.False( binds[5].TakesKeyFirst );
        Assert.False( binds[6].TakesKeyFirst );
        Assert.False( binds[14].TakesKeyFirst );
        Assert.True( binds[16].TakesKeyFirst );
    }

    [Theory]
    [InlineData( HyprlandModifiers.Ctrl | HyprlandModifiers.Alt, "DELETE", "Ctrl+Alt+Delete" )]
    [InlineData( HyprlandModifiers.Shift, "F10", "Shift+F10" )]
    [InlineData( HyprlandModifiers.Ctrl, "z", "Ctrl+Z" )]
    [InlineData( HyprlandModifiers.Ctrl | HyprlandModifiers.Shift, "Z", "Ctrl+Shift+Z" )]
    [InlineData( HyprlandModifiers.Alt, "TAB", "Alt+Tab" )]
    [InlineData( HyprlandModifiers.None, "Return", "Enter" )]
    [InlineData( HyprlandModifiers.None, "BackSpace", "Backspace" )]
    [InlineData( HyprlandModifiers.Ctrl, "space", "Ctrl+Space" )]
    [InlineData( HyprlandModifiers.None, "Prior", "PageUp" )]
    [InlineData( HyprlandModifiers.None, "Page_Down", "PageDown" )]
    [InlineData( HyprlandModifiers.Ctrl, "bracketleft", "Ctrl+[" )]
    [InlineData( HyprlandModifiers.Ctrl, "comma", "Ctrl+," )]
    [InlineData( HyprlandModifiers.Ctrl, "equal", "Ctrl+=" )]
    [InlineData( HyprlandModifiers.Ctrl, "5", "Ctrl+5" )]
    [InlineData( HyprlandModifiers.None, "f12", "F12" )]
    [InlineData( HyprlandModifiers.None, "mouse:275", "MouseBack" )]
    [InlineData( HyprlandModifiers.None, "mouse:278", "MouseBack" )]
    [InlineData( HyprlandModifiers.Ctrl, "mouse:276", "Ctrl+MouseForward" )]
    [InlineData( HyprlandModifiers.None, "mouse:279", "MouseExtra1" )]
    public void KeysMapToTheOverlayChordHyprlandWouldMatch( HyprlandModifiers modifiers, string key, string expected )
    {
        Assert.True( KeybindingSyntax.TryParse( expected, out var parsed, out _ ) );
        Assert.True( HyprlandChords.TryChord( Bind( modifiers, key ), out var chord ) );
        Assert.Equal( parsed.Chord, chord );
    }

    [Theory]
    [InlineData( HyprlandModifiers.Super, "K" )]
    [InlineData( HyprlandModifiers.Super | HyprlandModifiers.Shift, "F10" )]
    [InlineData( HyprlandModifiers.Caps, "A" )]
    [InlineData( HyprlandModifiers.Mod2, "A" )]
    [InlineData( HyprlandModifiers.Mod5, "A" )]
    [InlineData( HyprlandModifiers.None, "code:10" )]
    [InlineData( HyprlandModifiers.None, "" )]
    [InlineData( HyprlandModifiers.None, "mouse:272" )]
    [InlineData( HyprlandModifiers.None, "mouse_down" )]
    [InlineData( HyprlandModifiers.None, "switch:on:Lid Switch" )]
    [InlineData( HyprlandModifiers.None, "plus" )]
    [InlineData( HyprlandModifiers.None, "F25" )]
    [InlineData( HyprlandModifiers.None, "XF86AudioMute" )]
    [InlineData( HyprlandModifiers.None, "Print" )]
    public void KeysNoOverlayChordUsesMapToNothing( HyprlandModifiers modifiers, string key ) =>
        Assert.False( HyprlandChords.TryChord( Bind( modifiers, key ), out _ ) );

    [Theory]
    [InlineData( "global", "wayscriber:toggle-passthrough", "", true )]
    [InlineData( "global", "wayscriber:draw-hold", "", true )]
    [InlineData( "global", "obs:start-recording", "", false )]
    [InlineData( "exec", "wayscriber --toggle", "", true )]
    [InlineData( "exec", "~/.local/bin/wayscriber --passthrough", "", true )]
    [InlineData( "exec", "uwsm app -- 'wayscriber' --draw-toggle", "", true )]
    [InlineData( "execr", "pkill -USR1 wayscriber", "", true )]
    [InlineData( "exec", "wayscriber-helper", "", false )]
    [InlineData( "exec", "xdg-open https://example.org/wayscriber/docs", "Open Wayscriber docs", false )]
    [InlineData( "__lua", "176", "Toggle Wayscriber passthrough", true )]
    [InlineData( "__lua", "308", "Toggle Way Scriber", true )]
    [InlineData( "__lua", "312", "Toggle SharpMarker", false )]
    [InlineData( "killactive", "", "Close Wayscriber", false )]
    public void BindsThatRunSharpMarkerAreYours( string dispatcher, string arg, string description, bool yours )
    {
        var bind = new HyprlandBind { Dispatcher = dispatcher, Arg = arg, Description = description, HasDescription = description.Length > 0 };

        Assert.Equal( yours, bind.RunsSharpMarker );
    }

    [Fact]
    public void TheFixtureTakesTheDefaultShortcutsItBindsAndMarksSharpMarkersOwn( )
    {
        var taken = HyprlandKeyConflicts.Find( Fixture( ), new AppConfig( ) );

        var found = taken
            .Select( key => $"{key.Command.Value} {key.Chord} {(key.Yours ? "yours" : "taken")}" )
            .Order( StringComparer.Ordinal );

        Assert.Equal(
        [
            "edit.open-selection-properties Shift+F10 taken",
            "edit.undo Ctrl+Z taken",
            "input.open-command-palette Ctrl+K yours",
            "input.open-command-palette Ctrl+Shift+P yours",
            "present.toggle-help F1 taken",
            "present.toggle-passthrough F6 yours",
            "scenes.delete-scene Ctrl+Alt+Delete taken"
        ], found );
    }

    [Fact]
    public void ExplicitShortcutsReplaceDefaultsWhenFindingTakenKeys( )
    {
        var undo = new CommandId( "edit.undo" );
        var pen = new CommandId( CommandIds.ToolPen );
        var config = new AppConfig( ) with
        {
            Keybindings = new AppConfig( ).Keybindings
                .SetItem( undo, ["Ctrl+Alt+U"] )
                .SetItem( pen, ["F", "ctrl+mouseback"] )
        };

        var taken = HyprlandKeyConflicts.Find( Fixture( ), config );

        Assert.DoesNotContain( taken, key => key.Command == undo );
        var mouse = Assert.Single( taken, key => key.Command == pen );
        Assert.Equal( "Ctrl+MouseBack", mouse.Chord );
        Assert.Equal( "Ctrl+Mouse Back", mouse.Label );
        Assert.Equal( "exec playerctl previous", mouse.Bind.Action );
    }

    [Fact]
    public void TheMapAnswersForAChordInAnySpelling( )
    {
        var map = HyprlandKeyMap.From( Fixture( ) );

        Assert.Equal( "Close all windows", Assert.Single( map.Takers( "ctrl+alt+del" ) ).Action );
        Assert.Empty( map.Takers( "Ctrl+Shift+Z" ) );
        Assert.Empty( map.Takers( "not a chord" ) );
        Assert.Equal( 2, map.Takers( "Ctrl+K" ).Length + map.Takers( "Ctrl+Shift+P" ).Length );
    }

    [Fact]
    public void NoBindsTakeNothing( )
    {
        Assert.Empty( HyprlandKeyConflicts.Find( [], new AppConfig( ) ) );
        Assert.True( HyprlandKeyMap.Empty.IsEmpty );
    }
}
