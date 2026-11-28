using SharpMarker.Config;
using SharpMarker.Services.Shortcuts;
using static SharpMarker.Configurator.Tests.HyprlandTestBinds;
using static SharpMarker.Configurator.Tests.KeybindingEditorTests;

namespace SharpMarker.Configurator.Tests;

/// <summary>The Keybindings model's "Taken by Hyprland" filter, counts and warnings, with no window.</summary>
public sealed class KeybindingEditorHyprlandTests
{
    internal static readonly CommandId ContextMenuCommand = new( "edit.open-selection-properties" );

    internal static readonly CommandId DeletePage = new( "scenes.delete-scene" );

    internal static readonly CommandId Passthrough = new( "present.toggle-passthrough" );

    [Fact]
    public void WithoutHyprlandNothingIsTaken( )
    {
        var editor = new KeybindingEditor( new AppConfig( ) );

        Assert.Equal( 0, editor.Count( KeybindingFilter.TakenByHyprland ) );
        Assert.Empty( editor.HyprlandKeys( ContextMenuCommand ) );
        Assert.Empty( editor.Query( KeybindingFilter.TakenByHyprland, "", ConfiguratorText.English.Commands ) );
    }

    [Fact]
    public void TheFilterCountsCommandsWhoseShortcutsHyprlandTakesAndLeavesSharpMarkersOwnOut( )
    {
        var editor = new KeybindingEditor( new AppConfig( ), Map( [.. All] ) );

        Assert.Equal( 2, editor.Count( KeybindingFilter.TakenByHyprland ) );
        Assert.Equal( [DeletePage, ContextMenuCommand], Ids( editor.Query( KeybindingFilter.TakenByHyprland, "", ConfiguratorText.English.Commands ) ) );
        Assert.True( editor.IsTakenByHyprland( ContextMenuCommand ) );
        Assert.False( editor.IsTakenByHyprland( Passthrough ) );
        var own = Assert.Single( editor.HyprlandKeys( Passthrough ) );
        Assert.True( own.Yours );
        Assert.Equal( "F6", own.Chord );
        Assert.Equal( "Toggle Wayscriber passthrough", own.Bind.Action );
    }

    [Fact]
    public void ACommandCountsOnceHoweverManyOfItsShortcutsAreTaken( )
    {
        var config = With( (ContextMenuCommand, ["Shift+F10", "Ctrl+Alt+K", "Menu"]) );

        var editor = new KeybindingEditor( config, Map( [.. All] ) );

        Assert.Equal( 2, editor.Count( KeybindingFilter.TakenByHyprland ) );
        Assert.Equal( ["Shift+F10", "Ctrl+Alt+K"], editor.HyprlandKeys( ContextMenuCommand ).Select( key => key.Chord ) );
        Assert.Equal( "killactive", editor.HyprlandKeys( ContextMenuCommand )[1].Bind.Action );
    }

    [Fact]
    public void ChangingAShortcutAwayFromHyprlandClearsItsCount( )
    {
        var editor = new KeybindingEditor( new AppConfig( ), Map( [.. All] ) );

        var edit = editor.SetChords( ContextMenuCommand, ["Menu", "Ctrl+Alt+P"] );
        var next = new KeybindingEditor( edit.Config, editor.Hyprland );

        Assert.False( edit.IsPending );
        Assert.Equal( 1, next.Count( KeybindingFilter.TakenByHyprland ) );
        Assert.False( next.IsTakenByHyprland( ContextMenuCommand ) );
    }

    [Fact]
    public void WarningsNameNewChordsHyprlandTakesAndSkipHeldOnesAndSharpMarkersOwn( )
    {
        var editor = new KeybindingEditor( new AppConfig( ), Map( [.. All] ) );

        var warnings = editor.HyprlandWarnings( ContextMenuCommand, ["Shift+F10", "ctrl+alt+del", "F6", "Ctrl+Alt+9"] );

        var warning = Assert.Single( warnings );
        Assert.Equal( "Ctrl+Alt+Delete", warning.Chord );
        Assert.Equal( "Close all windows", warning.Bind.Action );
        Assert.Equal( ContextMenuCommand, warning.Command );
    }

    [Fact]
    public void TakersAnswerForAChordInAnySpelling( )
    {
        var editor = new KeybindingEditor( new AppConfig( ), Map( [.. All] ) );

        Assert.Equal( [ShiftF10], editor.HyprlandTakers( "shift+f10" ) );
        Assert.Equal( [F6], editor.HyprlandTakers( "F6" ) );
        Assert.Empty( editor.HyprlandTakers( "Ctrl+Alt+9" ) );
    }

    private static CommandId[] Ids( IEnumerable<KeybindingEntry> entries ) => [.. entries.Select( entry => entry.Command.Id )];
}
