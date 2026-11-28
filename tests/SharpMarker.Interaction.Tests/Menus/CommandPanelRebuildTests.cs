using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// The command palette keeps its rows until a revision they read, or an input the state does not hold, changes. A command, a configuration
/// reload and a language swap each show in the open palette at the next frame. A palette preview shows nothing in the palette's own rows,
/// which mark the value kept.
/// </summary>
public sealed class CommandPanelRebuildTests
{
    [Fact]
    public void ACommandThatChangesTheSessionChecksTheToolChosen( )
    {
        var s = Search( "Highlighter tool" );
        Assert.False( Row( s, "Highlighter tool" ).Checked );

        s.Command( CommandNames.EnterHighlighterMode );

        Assert.True( Row( s, "Highlighter tool" ).Checked );
    }

    [Fact]
    public void AConfigurationReloadShowsTheKeysItBinds( )
    {
        var s = Search( "Undo" );
        var config = s.App.State.Config;
        Assert.DoesNotContain( "F7", Row( s, "Undo" ).Shortcut, StringComparison.Ordinal );

        s.App.ApplyConfiguration( config with { Keybindings = config.Keybindings.SetItem( new( CommandIds.EditUndo ), ["F7"] ) } );

        Assert.Contains( "F7", Row( s, "Undo" ).Shortcut, StringComparison.Ordinal );
    }

    [Fact]
    public void ALanguageSwapShowsTheNewText( )
    {
        var s = Search( "Undo" );

        s.App.ApplyConfiguration( s.App.State.Config, PseudoLocale.Text );

        Assert.Contains( Rows( s ), row => row.Label == PseudoLocale.Expand( "Undo" ) );
    }

    private static Scenario Start( ) => Scenario.Start( new AppConfig { Overlay = new( ) { AnimatePalette = false } }, size: new( 1600, 900 ) );

    private static Scenario Search( string query ) => Start( )
        .Command( CommandNames.OpenCommandPalette )
        .Text( query );

    private static WidgetVisual[] Rows( Scenario s ) => s.App.Build( )
        .Where( node => node.Key.Owner == TestNodeNames.PaletteRow )
        .Select( node => node.Payload )
        .OfType<WidgetVisual>( )
        .ToArray( );

    private static WidgetVisual Row( Scenario s, string label ) => Rows( s ).First( row => row.Label == label );
}
