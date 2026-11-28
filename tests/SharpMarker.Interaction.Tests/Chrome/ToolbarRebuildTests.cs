using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// The toolbar keeps what it built until a revision it reads, or an input the state does not hold, changes. Each way the state changes,
/// a command, a configuration reload, a palette preview and a language swap, shows on the toolbar at the next frame.
/// </summary>
public sealed class ToolbarRebuildTests
{
    [Fact]
    public void ACommandThatChangesTheSessionShowsTheToolChosen( )
    {
        var s = Start( );
        Assert.False( Visual( s, CommandIds.ToolHighlighter ).Checked );

        s.Command( CommandNames.EnterHighlighterMode );

        Assert.True( Visual( s, CommandIds.ToolHighlighter ).Checked );
    }

    [Fact]
    public void ACommandThatChangesTheToolsShowsThePaletteChosen( )
    {
        var s = Start( );
        Assert.DoesNotContain( Swatch( 6 ), Nodes( s ).Keys );

        s.Command( CommandNames.ChoosePalette );

        Assert.Contains( Swatch( 6 ), Nodes( s ).Keys );
    }

    [Fact]
    public void AConfigurationReloadShowsTheKeysItBinds( )
    {
        var s = Start( );
        var config = s.App.State.Config;
        Assert.NotEqual( "F7", Visual( s, CommandIds.EditUndo ).Shortcut );

        s.App.ApplyConfiguration( config with { Keybindings = config.Keybindings.SetItem( new( CommandIds.EditUndo ), ["F7"] ) } );

        Assert.Equal( "F7", Visual( s, CommandIds.EditUndo ).Shortcut );
    }

    [Fact]
    public void APalettePreviewShowsTheLayoutItPreviews( )
    {
        var s = Start( );
        var regular = Nodes( s ).Keys.ToHashSet( );

        s
            .Command( PaletteCommandNames.Layout )
            .Key( TestKeys.End );

        Assert.Equal( ToolbarLayout.Advanced, s.App.State.Toolbar.Layout );
        Assert.False( regular.SetEquals( Nodes( s ).Keys ) );
    }

    [Fact]
    public void ALanguageSwapShowsTheNewText( )
    {
        var s = Start( );

        s.App.ApplyConfiguration( s.App.State.Config, PseudoLocale.Text );

        Assert.Equal( PseudoLocale.Expand( "Pen tool" ), Visual( s, CommandIds.ToolPen ).Label );
    }

    /// <summary>Wide enough that the style row shows every quick colour of the longer palette.</summary>
    private static Scenario Start( ) =>
        Scenario.Start( new AppConfig { Overlay = new( ) { AnimatePalette = false }, Toolbar = new( ) { IdleFade = false, ShortcutHints = true } },
            size: new( 1600, 900 ) );

    private static string Swatch( int index ) => "swatch:" + index;

    private static Dictionary<string, DisplayNode> Nodes( Scenario s ) => s
        .App.Build( )
        .Where( node => node.Key.Owner.StartsWith( TestNodeNames.Toolbar + ":", StringComparison.Ordinal ) )
        .ToDictionary( node => node.Key.Owner[(TestNodeNames.Toolbar.Length + 1)..] );

    private static WidgetVisual Visual( Scenario s, string id ) => Assert.IsType<WidgetVisual>( Nodes( s )[id].Payload );
}
