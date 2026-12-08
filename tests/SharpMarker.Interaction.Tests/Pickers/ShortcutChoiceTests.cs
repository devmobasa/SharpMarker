using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// Ctrl+E on a command with two keys or more asks which one to change: its keys show as chips with Add after them, so a change replaces,
/// adds or removes one key and keeps the others. Redo has Ctrl+Shift+Z and Ctrl+Y by default.
/// </summary>
public sealed partial class ShortcutChoiceTests
{
    private static readonly CommandId RedoId = new( CommandIds.EditRedo );

    [Fact]
    public void EnterReplacesTheChosenKeyAndKeepsTheOther( )
    {
        var s = OpenRedo( );

        Assert.Equal( ["Ctrl+Shift+Z · Default", "Ctrl+Y · Default", "+ Add"], Chips( s ) );
        Assert.Equal( "Ctrl+Shift+Z · Default", Focused( s ) );
        Assert.Equal( "←/→ choose · Enter changes it · Delete removes it · Escape closes", Line( s, 2 ) );
        Assert.Empty( s.Effects.OfType<SaveConfiguration>( ) );

        s.Key( TestKeys.Enter );

        Assert.Equal( "Replacing Ctrl+Shift+Z", Line( s, 1 ) );
        Assert.Empty( Chips( s ) );

        s.Key( TestKeys.CtrlAltY );

        Assert.Equal( ["Ctrl+Alt+Y", "Ctrl+Y"], Saved( s ) );
        Assert.Equal( "Redo now runs on Ctrl+Alt+Y / Ctrl+Y (was Ctrl+Shift+Z / Ctrl+Y)", s.App.State.Notices.Text );
        Assert.DoesNotContain( "shortcut-capture", s.Surfaces );
        Assert.Equal( "Ctrl+Alt+Y / Ctrl+Y", Row( s, "Redo" ).Shortcut );
    }

    [Fact]
    public void AddGivesTheCommandOneMoreKey( )
    {
        var s = OpenRedo( )
            .Key( TestKeys.End );

        Assert.Equal( "+ Add", Focused( s ) );
        Assert.Equal( "←/→ choose · Enter adds a shortcut · Escape closes", Line( s, 2 ) );

        s
            .Key( TestKeys.Delete )
            .Key( TestKeys.Enter );

        Assert.Empty( s.Effects.OfType<SaveConfiguration>( ) );
        Assert.Equal( "Adding a shortcut", Line( s, 1 ) );

        s.Key( TestKeys.CtrlAltY );

        Assert.Equal( ["Ctrl+Shift+Z", "Ctrl+Y", "Ctrl+Alt+Y"], Saved( s ) );
        Assert.Equal( "Redo now runs on Ctrl+Shift+Z / Ctrl+Y / Ctrl+Alt+Y (was Ctrl+Shift+Z / Ctrl+Y)", s.App.State.Notices.Text );
    }

    [Fact]
    public void DeleteRemovesOnlyTheChosenKeyAndTheChipsStay( )
    {
        var s = OpenRedo( )
            .Key( TestKeys.ArrowRight );

        Assert.Equal( "Ctrl+Y · Default", Focused( s ) );

        s.Key( TestKeys.Delete );

        Assert.Equal( ["Ctrl+Shift+Z"], Saved( s ) );
        Assert.Equal( "Redo now runs on Ctrl+Shift+Z (was Ctrl+Shift+Z / Ctrl+Y)", s.App.State.Notices.Text );
        Assert.Equal( ["Ctrl+Shift+Z · Default", "+ Add"], Chips( s ) );
        Assert.Equal( "+ Add", Focused( s ) );

        s
            .Key( TestKeys.Home )
            .Key( TestKeys.Backspace );

        Assert.Empty( Saved( s ) );
        Assert.Equal( "Redo has no shortcut now (removed Ctrl+Shift+Z)", s.App.State.Notices.Text );
        Assert.Equal( ["+ Add"], Chips( s ) );
        s.Key( TestKeys.Escape );
        Assert.DoesNotContain( "shortcut-capture", s.Surfaces );
        Assert.Contains( TestSurfaceNames.Palette, s.Surfaces );
    }

    [Fact]
    public void EscapeWhileRecordingGoesBackToTheChipsAndARefusalKeepsTheRecording( )
    {
        var s = OpenRedo( )
            .Key( TestKeys.ArrowRight )
            .Key( TestKeys.Enter );

        Assert.Equal( "Replacing Ctrl+Y", Line( s, 1 ) );

        s.Key( TestKeys.CtrlK );

        Assert.Equal( "Ctrl+K already runs Open command palette…", Refusal( s ) );
        Assert.Equal( "Replacing Ctrl+Y", Line( s, 1 ) );

        s.Key( TestKeys.Escape );

        Assert.Null( Refusal( s ) );
        Assert.Equal( "Ctrl+Y · Default", Focused( s ) );

        s.Key( TestKeys.Escape );

        Assert.DoesNotContain( "shortcut-capture", s.Surfaces );
        Assert.Empty( s.Effects.OfType<SaveConfiguration>( ) );
    }

    [Fact]
    public void AClickOnAChipRecordsForIt( )
    {
        var s = OpenRedo( );
        var chip = s
            .App.Build( )
            .Single( node => node.Key.Owner == "shortcut-capture:chip" && node.Key.Local == 1 ).Bounds.Center;

        s
            .Press( chip.X, chip.Y )
            .Release( );

        Assert.Equal( "Replacing Ctrl+Y", Line( s, 1 ) );

        s.Key( TestKeys.F7 );

        Assert.Equal( ["Ctrl+Shift+Z", "F7"], Saved( s ) );
    }

    [Fact]
    public void ACommandWithOneKeyStillTakesTheKeyAtOnce( )
    {
        var s = Scenario
            .Start( size: new( 1280, 800 ) )
            .Key( TestKeys.CtrlK )
            .Text( "undo" )
            .Key( TestKeys.CtrlE );

        Assert.Empty( Chips( s ) );
        Assert.Equal( "Now: Ctrl+Z", Line( s, 1 ) );

        s
            .Key( TestKeys.F7 )
            .Key( TestKeys.CtrlR );

        Assert.Equal( "Undo is back to Ctrl+Z (was F7)", s.App.State.Notices.Text );
    }

    private static Scenario OpenRedo( ) => Scenario
        .Start( size: new( 1280, 800 ) )
        .Key( TestKeys.CtrlK )
        .Text( "redo" )
        .Key( TestKeys.CtrlE );

    private static string[] Saved( Scenario s ) =>
    [
        .. s
            .Effects.OfType<SaveConfiguration>( )
            .Last( )
            .Config.Keybindings[RedoId]
    ];

    private static string[] Chips( Scenario s ) =>
    [
        .. s
            .App.Build( )
            .Where( node => node.Key.Owner == "shortcut-capture:chip" )
            .Select( node => (( WidgetVisual ) node.Payload).Label )
    ];

    private static string? Focused( Scenario s ) => s
        .App.Build( )
        .Where( node => node.Key.Owner == "shortcut-capture:chip" && (( WidgetVisual ) node.Payload).Focused )
        .Select( node => (( WidgetVisual ) node.Payload).Label )
        .SingleOrDefault( );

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
