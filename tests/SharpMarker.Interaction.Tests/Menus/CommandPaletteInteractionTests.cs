using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class CommandPaletteInteractionTests
{

    [Theory]
    [InlineData( TestKeys.Space, " " )]
    [InlineData( TestKeys.ArrowRight, "" )]
    public void PaletteOnlyEnterActivatesCommands( string key, string text )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.OpenCommandPalette )
            .Key( key, text: text );

        Assert.Contains( TestSurfaceNames.Palette, s.Surfaces );
        Assert.Empty( s.Effects );
    }

    [Fact]
    public void PaletteHasRecentsQueryGeometrySafeDeletionAndClampedVisibleNavigation( )
    {
        // The palette has landed.
        var s = Scenario
            .Start( )
            .Command( CommandNames.OpenCommandPalette )
            .Text( "rectangle tool" )
            .Key( TestKeys.Enter )
            .Command( CommandNames.OpenCommandPalette )
            .Advance( 1100 );

        var query = s
            .App.Build( )
            .Single( node => node.Key.Owner == "palette:query" );

        Assert.Equal( new Rect2( 158, 120, 644, 156 ), query.Bounds );
        Assert.Contains( s.App.Build( ), node => node.Payload is WidgetVisual { Label: "Rectangle tool" } );
        s
            .Text( "alpha beta" )
            .Key( "Ctrl+Backspace" );

        Assert.Equal( "alpha ", QueryText( s ) );
        s
            .Text( "😀" )
            .Key( TestKeys.Backspace );

        Assert.Equal( "alpha ", QueryText( s ) );
        s
            .Key( TestKeys.CtrlU )
            .Key( TestKeys.Home )
            .Key( TestKeys.Up );

        Assert.Equal( 1, s
            .App.Build( )
            .Single( node => node.Key.Owner == TestNodeNames.PaletteRow && node.Payload is WidgetVisual { Focused: true } )
            .Key.Local );

        s.Text( "zzzzzznotacommand" );
        Assert.Contains( s.App.Build( ), node => node.Payload is WidgetVisual { Label: "Search Settings for “zzzzzznotacommand”" } );
    }

    [Fact]
    public void PaletteQueryHoldsAtMostSixtyFourCharactersFromKeysOrInputMethodCommits( )
    {
        var full = new string( 'a', 64 );
        var s = Scenario
            .Start( )
            .Command( CommandNames.OpenCommandPalette );

        for ( var index = 0; index < 70; index++ )
        {
            s.Key( TestKeys.A, text: "a" );
        }

        Assert.Equal( full, QueryText( s ) );

        s.Text( "bcd" );
        Assert.Equal( full, QueryText( s ) );

        s
            .Key( TestKeys.Backspace )
            .Text( "bcd" );

        Assert.Equal( new string( 'a', 63 ) + "b", QueryText( s ) );

        s
            .Key( TestKeys.Backspace )
            .Text( "😀" );

        Assert.Equal( new string( 'a', 63 ), QueryText( s ) );
        Assert.Equal( new string( 'a', 63 ), s.App.Router.TextInput?.Text );
    }

    [Fact]
    public void HeldBackspaceKeepsDeletingFromThePaletteQueryUntilItIsReleased( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.OpenCommandPalette )
            .Text( "pen tool" )
            .Key( TestKeys.Backspace );

        Assert.Equal( "pen too", QueryText( s ) );

        s
            .Key( TestKeys.Backspace, repeat: true )
            .Key( TestKeys.Backspace, repeat: true )
            .Key( TestKeys.Backspace, repeat: true );

        Assert.Equal( "pen ", QueryText( s ) );

        s
            .Key( TestKeys.Backspace, repeat: true )
            .Key( TestKeys.Backspace, repeat: true )
            .Key( TestKeys.Backspace, repeat: true )
            .Key( TestKeys.Backspace, repeat: true );

        Assert.Equal( "", s.App.Router.TextInput?.Text );

        s
            .Key( TestKeys.Backspace, pressed: false )
            .Text( "line" )
            .Key( TestKeys.Backspace, repeat: true );

        Assert.Equal( "line", QueryText( s ) );
    }

    private static string QueryText( Scenario s ) =>
        Assert.IsType<InlineTextFieldVisual>( s
                .App.Build( )
                .Single( node => node.Key.Owner == "palette:query" )
                .Payload ).Text;

    [Fact]
    public void PaletteTextRepeatsWithoutChangingItsKeyboardFocus( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.OpenCommandPalette )
            .Key( TestKeys.A, text: "a" )
            .Key( TestKeys.A, text: "a", repeat: true );

        Assert.Equal( "aa", QueryText( s ) );
    }

    [Fact]
    public void EmptyPaletteIncludesTheCatalogueAfterPaletteOnlyRecents( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterRectangleMode )
            .Command( CommandNames.OpenCommandPalette );

        s.Key( TestKeys.End );
        var last = s
            .App.Build( )
            .Last( node => node.Key.Owner == TestNodeNames.PaletteRow );

        Assert.True( last.Key.Local > 5, "Opening a palette must allow browsing commands even after shortcut/toolbar use." );
        s
            .Key( TestKeys.Home )
            .Text( "line tool" )
            .Key( TestKeys.Enter )
            .Command( CommandNames.OpenCommandPalette );

        var first = s
            .App.Build( )
            .First( node => node.Key.Owner == TestNodeNames.PaletteRow && node.Payload is WidgetVisual { Kind: WidgetKind.Command } );

        Assert.Equal( "Line tool", Assert.IsType<WidgetVisual>( first.Payload )
            .Label );
    }

    [Fact]
    public void SinglePaletteResultHasAGroupHeadingAndNarrowStyleKeepsAnEdgeMargin( )
    {
        // Only Redo has Ctrl+Y, so the search finds one command.
        var s = Scenario
            .Start( size: new( 400, 600 ) )
            .Command( CommandNames.OpenCommandPalette )
            .Text( "ctrl+y" );

        var nodes = s.App.Build( );
        Assert.Equal( 128, nodes.Single( node => node.Key.Owner == "palette:panel" )
            .Bounds.Height );

        Assert.All( nodes.Where( node => node.Key.Owner.StartsWith( "toolbar:", StringComparison.Ordinal ) ), node =>
        {
            Assert.InRange( node.Bounds.Left, 8, 392 );
            Assert.InRange( node.Bounds.Right, 8, 392 );
        } );
    }

    [Fact]
    public void PaletteShowsBindingsAndUnavailableCommands( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.OpenCommandPalette )
            .Text( "Delete" );

        var rows = s
            .App.Build( )
            .Where( node => node.Key.Owner == TestNodeNames.PaletteRow )
            .ToArray( );

        Assert.Contains( rows, node => node.Payload is WidgetVisual { Enabled: false } );

        // Command shortcuts have their own painted badge, separate from the label.
        Assert.Contains( rows,
            node => node.Payload is WidgetVisual widget && widget.Label.Contains( "Delete", StringComparison.Ordinal ) && widget.Shortcut is { Length: > 0 } );
    }

    [Theory]
    [InlineData( CommandNames.OpenCommandPalette, "palette:hint" )]
    [InlineData( "menu", "menu:footer" )]
    public void DisabledRowsExposeTheirReason( string command, string footer )
    {
        var s = Scenario.Start( );
        if ( command == "menu" )
        {
            s
                .Press( 500, 250, button: MouseButton.Right )
                .Release( button: MouseButton.Right );
        }
        else
        {
            s
                .Command( command )
                .Text( "undo" );
        }

        var row = s
            .App.Build( )
            .First( node => node.Payload is WidgetVisual { Enabled: false, Kind: WidgetKind.Command } );

        s.Move( row.Bounds.Center.X, row.Bounds.Center.Y );
        var reason = Assert.IsType<WidgetVisual>( s
            .App.Build( )
            .Single( node => node.Key.Owner == footer )
            .Payload );

        Assert.StartsWith( "Nothing to undo", reason.Label, StringComparison.Ordinal );
    }

    [Fact]
    public void DisabledPaletteClickKeepsTheSearchOpen( )
    {
        // Undo and Undo all both wait for something to undo; the first row is clicked.
        var s = Scenario
            .Start( )
            .Command( CommandNames.OpenCommandPalette )
            .Text( "undo" );

        var row = s
            .App.Build( )
            .First( node => node.Key.Owner == TestNodeNames.PaletteRow );

        s
            .Press( row.Bounds.Center.X, row.Bounds.Center.Y )
            .Release( );

        Assert.Contains( TestSurfaceNames.Palette, s.Surfaces );
        Assert.Equal( 0, s.UndoCount );
    }

    [Fact]
    public void CanvasPngRowExplainsPracticeRefusalAndRunsAfterSkip( )
    {
        const string label = "Copy canvas PNG";
        var s = Scenario
            .Start( )
            .Press( 200, 300 )
            .Move( 300, 350 )
            .Release( )
            .Command( CommandNames.ReplayTour )
            .Command( CommandNames.OpenCommandPalette )
            .Text( label );

        var practiceRow = PaletteRow( s, label );
        var at = practiceRow.Bounds.Center;
        s.Move( at.X, at.Y );

        Assert.False( Assert.IsType<WidgetVisual>( practiceRow.Payload ).Enabled );
        var hint = s.App.Build( ).Single( node => node.Key.Owner == "palette:hint" );
        Assert.StartsWith( "Choose Skip tour before using this action.", Assert.IsType<WidgetVisual>( hint.Payload ).Label, StringComparison.Ordinal );

        s.Press( at.X, at.Y ).Release( );

        Assert.Contains( TestSurfaceNames.Palette, s.Surfaces );
        Assert.Empty( s.Effects.OfType<ExportCanvas>( ) );

        s
            .Key( TestKeys.Escape )
            .Key( TestKeys.Escape, pressed: false )
            .Key( "Shift+Escape" )
            .Command( CommandNames.OpenCommandPalette )
            .Text( label );

        var availableRow = PaletteRow( s, label );
        Assert.True( Assert.IsType<WidgetVisual>( availableRow.Payload ).Enabled );

        s.Key( TestKeys.Enter );

        Assert.DoesNotContain( TestSurfaceNames.Palette, s.Surfaces );
        Assert.Single( s.Effects.OfType<ExportCanvas>( ) );
    }

    private static DisplayNode PaletteRow( Scenario s, string label ) => s.App
        .Build( )
        .Single( node => node.Key.Owner == TestNodeNames.PaletteRow && node.Payload is WidgetVisual widget && widget.Label == label );
}
