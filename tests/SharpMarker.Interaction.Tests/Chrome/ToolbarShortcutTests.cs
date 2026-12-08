using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// Ctrl+Shift+click on a toolbar command asks for its new shortcut, as in Wayscriber, in the panel Ctrl+E opens over the palette. It
/// opens on release over the same button, instead of running the command, and works for rows of the toolbar's menus too.
/// </summary>
public sealed class ToolbarShortcutTests
{
    private const Modifiers CtrlShift = Modifiers.Ctrl | Modifiers.Shift;

    [Fact]
    public void CtrlShiftClickOnAToolAsksForItsShortcutInsteadOfChoosingIt( )
    {
        var s = Start( );
        Click( s, "toolbar:tool.line", CtrlShift );

        Assert.Equal( "Change the shortcut for Line tool", Line( s, 0 ) );
        Assert.Equal( "Now: no key · Shift + drag draws one", Line( s, 1 ) );
        Assert.Equal( Tool.Pen, s.App.State.Session.Tools.CurrentTool );

        s.Key( TestKeys.CtrlAltJ );

        var saved = Assert.Single( s.Effects.OfType<SaveConfiguration>( ) ).Config;

        Assert.Equal( ["Ctrl+Alt+J"], saved.Keybindings[new CommandId( CommandIds.ToolLine )] );
        Assert.DoesNotContain( "shortcut-capture", s.Surfaces );
        s.Key( TestKeys.CtrlAltJ );
        Assert.Equal( Tool.Line, s.App.State.Session.Tools.CurrentTool );
    }

    /// <summary>Redo has nothing to redo when the overlay opens, but its key can still be changed.</summary>
    [Fact]
    public void AnUnavailableCommandStillTakesANewShortcut( )
    {
        var s = Start( );
        Assert.False( Assert.IsType<WidgetVisual>( s
                .App.Build( )
                .Single( node => node.Key.Owner == "toolbar:edit.redo" )
                .Payload )
            .Enabled );

        Click( s, "toolbar:edit.redo", CtrlShift );

        Assert.Equal( "Change the shortcut for Redo", Line( s, 0 ) );
        Assert.Null( s.App.State.Notices.Text );
    }

    [Fact]
    public void RowsOfTheToolbarsMenusAskForTheirShortcutToo( )
    {
        var s = Start( );
        Click( s, "toolbar:overflow" );
        Click( s, "toolbar-popup:input.open-command-palette", CtrlShift );

        Assert.Equal( "Change the shortcut for Open command palette…", Line( s, 0 ) );
        Assert.DoesNotContain( TestSurfaceNames.Palette, s.Surfaces );
        s.Key( TestKeys.Escape );
        Assert.DoesNotContain( "shortcut-capture", s.Surfaces );
        Assert.Contains( TestSurfaceNames.ToolbarPopup, s.Surfaces );
        Assert.Empty( s.Effects.OfType<SaveConfiguration>( ) );

        // The palette has two keys, so the panel asks which one to change first; Enter replaces Ctrl+K.
        Click( s, "toolbar-popup:input.open-command-palette", CtrlShift );
        s
            .Key( TestKeys.Enter )
            .Key( TestKeys.CtrlAltJ );
        var row = s
            .App.Build( )
            .Single( node => node.Key.Owner == "toolbar-popup:input.open-command-palette" );

        Assert.Equal( "Ctrl+Alt+J / Ctrl+Shift+P", Assert.IsType<WidgetVisual>( row.Payload ).Shortcut );
    }

    /// <summary>Controls without a shortcut of their own, such as Pin, do what a plain click does; a release elsewhere does nothing.</summary>
    [Fact]
    public void ControlsWithoutShortcutsAndReleasesElsewhereAskForNothing( )
    {
        var s = Start( );
        Click( s, "toolbar:pin", CtrlShift );
        Assert.True( s.App.State.Toolbar.Pinned );
        Assert.DoesNotContain( "shortcut-capture", s.Surfaces );

        var line = Center( s, "toolbar:tool.line" );
        s
            .Press( line.X, line.Y, CtrlShift )
            .Move( 900, 600, CtrlShift )
            .Release( CtrlShift );

        Assert.DoesNotContain( "shortcut-capture", s.Surfaces );
        Assert.Equal( Tool.Pen, s.App.State.Session.Tools.CurrentTool );

        Click( s, "toolbar:tool.line", Modifiers.Ctrl );
        Assert.DoesNotContain( "shortcut-capture", s.Surfaces );
        Assert.Equal( Tool.Line, s.App.State.Session.Tools.CurrentTool );
    }

    private static Scenario Start( ) => Scenario.Start( size: new( 1920, 1080 ) );

    private static void Click( Scenario s, string owner, Modifiers mods = Modifiers.None )
    {
        var center = Center( s, owner );
        s
            .Press( center.X, center.Y, mods )
            .Release( mods );
    }

    private static Point2 Center( Scenario s, string owner ) => s
        .App.Build( )
        .Single( node => node.Key.Owner == owner ).Bounds.Center;

    private static string? Line( Scenario s, int index ) => s
        .App.Build( )
        .Where( node => node.Key.Owner == "shortcut-capture:line" && node.Key.Local == index )
        .Select( node => (( WidgetVisual ) node.Payload).Label )
        .SingleOrDefault( );
}
