using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// Shortcuts changed from the palette: Ctrl+Enter (or Ctrl+E) and a key give the focused command that key, Ctrl+Delete takes its keys away and Ctrl+R
/// gives the default back. A key another command has is refused by name, the change is saved and takes effect at once.
/// </summary>
public sealed class ShortcutEditingTests
{
    [Fact]
    public void CtrlEnterAsksForANewShortcutAsRexDoes( )
    {
        var s = Palette( "undo" )
            .Key( "Ctrl+Enter" );

        Assert.Equal( "Change the shortcut for Undo", Line( s, 0 ) );
        Assert.Contains( "shortcut-capture", s.Surfaces );
    }

    [Fact]
    public void CtrlEnterOnAResultRowRunsIt( )
    {
        var s = Scenario.StartCanvas( ).Command( CommandNames.NewScene ).Command( CommandNames.OpenCommandPalette );
        var page = s.Session.Document.Scenes[0].Id;

        s.Key( "Ctrl+Enter" );

        Assert.Equal( page, s.Scene.Id );
        Assert.DoesNotContain( "shortcut-capture", s.Surfaces );
    }

    [Fact]
    public void CtrlEAndAKeyGiveTheFocusedCommandThatKey( )
    {
        var s = Palette( "undo" )
            .Key( TestKeys.CtrlE );

        Assert.Equal( "Change the shortcut for Undo", Line( s, 0 ) );
        Assert.Equal( "Now: Ctrl+Z", Line( s, 1 ) );

        s.Key( "Ctrl+Alt+U" );

        var saved = Assert.Single( s.Effects.OfType<SaveConfiguration>( ) ).Config;

        var undo = new CommandId( CommandIds.EditUndo );
        Assert.Equal( ["Ctrl+Alt+U"], saved.Keybindings[undo] );
        Assert.Equal( undo, saved.KeybindingOrder[^1] );
        Assert.Equal( "Undo now runs on Ctrl+Alt+U (was Ctrl+Z)", s.App.State.Notices.Text );
        Assert.DoesNotContain( "shortcut-capture", s.Surfaces );
        Assert.Equal( "Ctrl+Alt+U", Row( s, "Undo" )
            .Shortcut );

        s
            .Key( TestKeys.Escape )
            .Press( 300, 400 )
            .Move( 360, 440 )
            .Release( )
            .Key( TestKeys.CtrlZ );

        Assert.Equal( 1, s.UndoCount );
        s.Key( "Ctrl+Alt+U" );
        Assert.Equal( 0, s.UndoCount );
    }

    /// <summary>A key another command has is refused with that command's name; the panel stays for another try and Escape leaves it.</summary>
    [Fact]
    public void AKeyAnotherCommandHasIsRefused( )
    {
        var s = Palette( "undo" )
            .Key( TestKeys.CtrlE );

        s.Key( TestKeys.CtrlK );

        Assert.Equal( "Ctrl+K already runs Open command palette…", Refusal( s ) );
        Assert.Empty( s.Effects.OfType<SaveConfiguration>( ) );
        s.Key( TestKeys.CtrlZ );
        Assert.Equal( "Ctrl+Z is already its shortcut", Refusal( s ) );
        s.Key( TestKeys.Escape );
        Assert.DoesNotContain( "shortcut-capture", s.Surfaces );
        Assert.Contains( TestSurfaceNames.Palette, s.Surfaces );
    }

    /// <summary>
    /// A modifier alone waits for its key, a key with Super or one with no name cannot be a shortcut, and the panel takes no text.
    /// </summary>
    [Fact]
    public void AModifierAloneWaitsAndSuperIsRefused( )
    {
        var s = Palette( "undo" )
            .Key( TestKeys.CtrlE );

        s.Send( new KeyEvent( 0, ( KeyCode ) 0xffe3, "", true, false, Modifiers.Ctrl ) );
        Assert.Null( Refusal( s ) );
        s.Send( new KeyEvent( 0, KeyCode.U, "u", true, false, Modifiers.Super ) );

        Assert.Equal( "That key cannot be a shortcut", Refusal( s ) );
        Assert.Contains( "shortcut-capture", s.Surfaces );
        s.Send( new KeyEvent( 0, ( KeyCode ) 0xffe3, "", true, false, Modifiers.Ctrl ) );
        Assert.Equal( "That key cannot be a shortcut", Refusal( s ) );

        // A key the overlay has no name for, as Insert, is refused, not taken for a modifier.
        s
            .Key( TestKeys.CtrlK )
            .Send( new KeyEvent( 0, ( KeyCode ) 0xff63, "", true, false, Modifiers.None ) );

        Assert.Equal( "That key cannot be a shortcut", Refusal( s ) );
        Assert.False( s
            .App.State.Surfaces.Items.Single( surface => surface.Id.Value == "shortcut-capture" )
            .Traits.HasFlag( SurfaceTraits.AcceptsText ) );
    }

    /// <summary>Ctrl+Delete takes the keys away; Ctrl+R gives the default back, and says so when it already has it.</summary>
    [Fact]
    public void CtrlDeleteTakesTheKeysAwayAndCtrlRGivesTheDefaultBack( )
    {
        var s = Palette( "undo" )
            .Key( TestKeys.CtrlDelete );

        var undo = new CommandId( CommandIds.EditUndo );
        Assert.Empty( s
            .Effects.OfType<SaveConfiguration>( )
            .Last( )
            .Config.Keybindings[undo] );

        Assert.Equal( "Undo has no shortcut now (removed Ctrl+Z)", s.App.State.Notices.Text );
        Assert.Empty( s.App.Commands.Bindings( undo ) );

        s.Key( TestKeys.CtrlR );
        Assert.False( s
            .Effects.OfType<SaveConfiguration>( )
            .Last( )
            .Config.Keybindings.ContainsKey( undo ) );

        Assert.Equal( "Undo is back to Ctrl+Z", s.App.State.Notices.Text );
        var saves = s
            .Effects.OfType<SaveConfiguration>( )
            .Count( );

        s.Key( TestKeys.CtrlR );

        Assert.Equal( "Undo already has its default shortcut", s.App.State.Notices.Text );
        Assert.Equal( saves, s
            .Effects.OfType<SaveConfiguration>( )
            .Count( ) );

        s
            .Key( TestKeys.Escape )
            .Press( 300, 400 )
            .Move( 360, 440 )
            .Release( )
            .Key( TestKeys.CtrlZ );

        Assert.Equal( 0, s.UndoCount );
    }

    /// <summary>A reset whose default key another command has taken meanwhile is refused with that command's name.</summary>
    [Fact]
    public void AResetWhoseDefaultIsTakenIsRefused( )
    {
        var s = Palette( "undo" )
            .Key( TestKeys.CtrlDelete )
            .Key( TestKeys.Escape );

        Open( s, "redo" )
            .Key( TestKeys.CtrlE )
            .Key( TestKeys.Enter )
            .Key( TestKeys.CtrlZ )
            .Key( TestKeys.Escape );

        var saves = s
            .Effects.OfType<SaveConfiguration>( )
            .Count( );

        Open( s, "undo" )
            .Key( TestKeys.CtrlR );

        Assert.Equal( "Not reset: Ctrl+Z runs Redo now", s.App.State.Notices.Text );
        Assert.Equal( saves, s
            .Effects.OfType<SaveConfiguration>( )
            .Count( ) );
    }

    /// <summary>Key groups the overlay was built with keep working after a change, as after a configuration reload.</summary>
    [Fact]
    public void KeyGroupsSurviveAChange( )
    {
        var time = new ManualTimeProvider( );
        var defaults = new CommandCatalog( new AppConfig( ), UiText.English.Commands, UiText.English.Drag );
        var group = new CommandChordGroup( "Ctrl+G", [
            defaults.Get( CommandNames.PreviousScene )
                .Id,
            defaults.Get( CommandNames.NextScene )
                .Id
        ] );

        var app = new InteractionController( new AppConfig( ), time, new TestTextLayout( ), new( 800, 600 ), chordGroups: [group] );
        app.Handle( new KeyEvent( time.GetTimestamp( ), KeyCode.K, "", true, false, Modifiers.Ctrl ) );
        app.Handle( new TextCommit( time.GetTimestamp( ), "undo", 0, 0 ) );
        app.Handle( new KeyEvent( time.GetTimestamp( ), KeyCode.Delete, "", true, false, Modifiers.Ctrl ) );

        Assert.Equal( 2, app.Commands.Matches( new( 0, KeyCode.G, "", true, false, Modifiers.Ctrl ) )
            .Count );

        app.ApplyConfiguration( new AppConfig( ) );
        Assert.Equal( 2, app.Commands.Matches( new( 0, KeyCode.G, "", true, false, Modifiers.Ctrl ) )
            .Count );
    }

    /// <summary>
    /// A reset that the catalogue would not honour is refused: Copy shapes shares Ctrl+C with the full-screen screenshot only while neither
    /// has keys of its own, so with the screenshot given Ctrl+C, Copy shapes cannot have it back; with neither, it can.
    /// </summary>
    [Fact]
    public void AResetOfASharedKeyIsRefusedWhenTheOtherCommandHasItOfItsOwn( )
    {
        var s = Configured( ("edit.copy", []), ("share.capture-clipboard-full", ["Ctrl+C"]) );

        Open( s, "copy shapes" )
            .Key( TestKeys.CtrlR );

        Assert.Equal( "Not reset: Ctrl+C runs Screenshot: full screen to clipboard now", s.App.State.Notices.Text );
        Assert.Empty( s.Effects.OfType<SaveConfiguration>( ) );

        var shared = Configured( ("edit.copy", []) );
        Open( shared, "copy shapes" )
            .Key( TestKeys.CtrlR );

        Assert.Equal( "Copy shapes is back to Ctrl+C / Ctrl+Alt+C", shared.App.State.Notices.Text );
        Assert.Equal( 2, shared.App.Commands.Matches( new( 0, KeyCode.C, "", true, false, Modifiers.Ctrl ) )
            .Count );
    }

    /// <summary>
    /// With Undo and then Redo both given Ctrl+Z, Undo has it; resetting Undo would hand it to Redo, which comes first once Undo has no
    /// keys of its own, so the reset is refused and Undo keeps it.
    /// </summary>
    [Fact]
    public void AResetThatWouldHandItsKeyToAnotherCommandIsRefused( )
    {
        var s = Configured( ("edit.undo", ["Ctrl+Z"]), ("edit.redo", ["Ctrl+Z"]) );

        Open( s, "undo" )
            .Key( TestKeys.CtrlR );

        Assert.Equal( "Not reset: the configuration gives Ctrl+Z to Redo too", s.App.State.Notices.Text );
        Assert.Empty( s.Effects.OfType<SaveConfiguration>( ) );
        Assert.Equal( "edit.undo", Assert.Single( s.App.Commands.Matches( new( 0, KeyCode.Z, "", true, false, Modifiers.Ctrl ) ) )
            .Id.Value );
    }

    /// <summary>
    /// Clearing a command whose configured key another command holds takes that key from its configuration too, so it does not come back
    /// once the other command lets it go.
    /// </summary>
    [Fact]
    public void ClearingTakesAwayKeysAnotherCommandHolds( )
    {
        var s = Configured( ("edit.undo", ["Ctrl+Z"]), ("edit.redo", ["Ctrl+Z"]) );

        Open( s, "redo" )
            .Key( TestKeys.CtrlDelete )
            .Key( TestKeys.Escape );

        Assert.Equal( "Redo has no shortcut now", s.App.State.Notices.Text );
        Assert.Empty( s
            .Effects.OfType<SaveConfiguration>( )
            .Last( )
            .Config.Keybindings[new( "edit.redo" )] );

        Open( s, "undo" )
            .Key( TestKeys.CtrlE )
            .Key( "Ctrl+Alt+U" );

        Assert.Empty( s.App.Commands.Bindings( new( "edit.redo" ) ) );
    }

    /// <summary>A key the configuration gives another command too, held from it until now, goes to it with the change, which says so.</summary>
    [Fact]
    public void AKeyThatGoesToAnotherCommandIsNamed( )
    {
        var s = Configured( ("edit.undo", ["Ctrl+Z"]), ("edit.redo", ["Ctrl+Z"]) );

        Open( s, "undo" )
            .Key( TestKeys.CtrlE )
            .Key( "Ctrl+Alt+U" );

        Assert.Equal( "Undo now runs on Ctrl+Alt+U (was Ctrl+Z); Ctrl+Z runs Redo now", s.App.State.Notices.Text );
        Assert.Equal( "edit.redo", Assert.Single( s.App.Commands.Matches( new( 0, KeyCode.Z, "", true, false, Modifiers.Ctrl ) ) )
            .Id.Value );
    }

    /// <summary>A command with no keys of its own whose default another command holds is told who holds it, not that it has its default.</summary>
    [Fact]
    public void AResetOfAShadowedDefaultNamesItsHolder( )
    {
        var s = Configured( ("edit.redo", ["Ctrl+Z"]) );

        Open( s, "undo" )
            .Key( TestKeys.CtrlR );

        Assert.Equal( "Not reset: Ctrl+Z runs Redo now", s.App.State.Notices.Text );
        Assert.Empty( s.Effects.OfType<SaveConfiguration>( ) );
    }

    /// <summary>The palette searches again after a change: a search for a key lists the command that has it now, the focus staying put.</summary>
    [Fact]
    public void ASearchForAKeyFollowsAChange( )
    {
        var s = Configured( ("edit.undo", ["Ctrl+Z"]), ("edit.redo", ["Ctrl+Z"]) );
        Open( s, "Ctrl+Z" );
        Assert.Contains( "Undo", Labels( s ) );
        Assert.DoesNotContain( "Redo", Labels( s ) );

        s
            .Key( TestKeys.CtrlE )
            .Key( "Ctrl+Alt+U" );

        Assert.Contains( "Redo", Labels( s ) );
        Assert.DoesNotContain( "Undo", Labels( s ) );
    }

    /// <summary>A held Ctrl+Delete makes one change: its repeats do not go on to clear the command that takes the cleared row's place.</summary>
    [Fact]
    public void AHeldEditingKeyMakesOneChange( )
    {
        var s = Configured( ("edit.undo", ["Ctrl+Z"]), ("edit.redo", ["Ctrl+Z"]) );
        Open( s, "Ctrl+Z" )
            .Key( TestKeys.CtrlDelete );

        Assert.Contains( "Redo", Labels( s ) );

        s.Send( new KeyEvent( 0, KeyCode.Delete, "", true, true, Modifiers.Ctrl ) );

        Assert.NotEmpty( s.App.Commands.Bindings( new( "edit.redo" ) ) );
    }

    /// <summary>A click under way when a change brings another row into its place runs nothing on its release.</summary>
    [Fact]
    public void AClickUnderWayRunsNoRowThatTookItsPlace( )
    {
        var s = Configured( ("edit.undo", ["Ctrl+Z"]), ("edit.redo", ["Ctrl+Z"]) );

        // Two strokes, one undone: both Undo and Redo can run.
        s
            .Press( 300, 400 )
            .Move( 360, 440 )
            .Release( )
            .Press( 300, 500 )
            .Move( 360, 540 )
            .Release( )
            .Key( TestKeys.CtrlZ );

        Open( s, "Ctrl+Z" );
        var row = s
            .App.Build( )
            .First( node => node.Key.Owner == TestNodeNames.PaletteRow ).Bounds.Center;

        s
            .Press( row.X, row.Y )
            .Key( TestKeys.CtrlDelete )
            .Release( );

        Assert.Contains( TestSurfaceNames.Palette, s.Surfaces );
        Assert.Single( s.Scene.Shapes );
    }

    private static string[] Labels( Scenario s ) =>
    [
        .. s
            .App.Build( )
            .Where( node => node.Key.Owner == TestNodeNames.PaletteRow )
            .Select( node => (( WidgetVisual ) node.Payload).Label )
    ];

    /// <summary>Ctrl+E with a button down on a row is refused: the row's release would run it under the panel and keep the keys till then.</summary>
    [Fact]
    public void CtrlEWaitsForAPressOnTheList( )
    {
        var s = Palette( "undo" );
        var row = s
            .App.Build( )
            .First( node => node.Key.Owner == TestNodeNames.PaletteRow ).Bounds.Center;

        s
            .Press( row.X, row.Y )
            .Key( TestKeys.CtrlE );

        Assert.Equal( "Finish the pointer interaction first", s.App.State.Notices.Text );
        Assert.DoesNotContain( "shortcut-capture", s.Surfaces );
        s.Release( );
        Assert.DoesNotContain( "shortcut-capture", s.Surfaces );
    }

    /// <summary>With the palette's own key set to Ctrl+E, Ctrl+E inside it still changes a shortcut instead of closing it.</summary>
    [Fact]
    public void TheEditingKeysComeBeforeThePalettesOwnKey( )
    {
        var s = Configured( ("input.open-command-palette", ["Ctrl+E"]) );

        s
            .Key( TestKeys.CtrlE )
            .Text( "undo" )
            .Key( TestKeys.CtrlE );

        Assert.Contains( TestSurfaceNames.Palette, s.Surfaces );
        Assert.Contains( "shortcut-capture", s.Surfaces );
    }

    private static Scenario Configured( params (string Id, string[] Keys)[] bindings )
    {
        var config = new AppConfig( );
        foreach ( var (id, keys) in bindings )
        {
            config = config with { Keybindings = config.Keybindings.SetItem( new( id ), [.. keys] ), KeybindingOrder = [.. config.KeybindingOrder, new( id )] };
        }

        return Scenario.Start( config, size: new( 1280, 800 ) );
    }

    private static Scenario Palette( string query ) => Open( Scenario.Start( size: new( 1280, 800 ) ), query );

    private static Scenario Open( Scenario s, string query ) => s
        .Key( TestKeys.CtrlK )
        .Text( query );

    private static string? Line( Scenario s, int index ) => s
        .App.Build( )
        .Where( node => node.Key.Owner == "shortcut-capture:line" && node.Key.Local == index )
        .Select( node => (( WidgetVisual ) node.Payload).Label )
        .SingleOrDefault( );

    private static string? Refusal( Scenario s ) => s
        .App.Build( )
        .Where( node => node.Key.Owner == "shortcut-capture:refusal" )
        .Select( node => (( WidgetVisual ) node.Payload).Label )
        .SingleOrDefault( );

    private static WidgetVisual Row( Scenario s, string label ) => s
        .App.Build( )
        .Where( node => node.Key.Owner == TestNodeNames.PaletteRow )
        .Select( node => ( WidgetVisual ) node.Payload )
        .First( visual => visual.Label == label );
}
