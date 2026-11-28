using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// The status line keeps its text and its layout until a revision they read, or an input the state does not hold, changes. Each way the
/// state changes, a command, a configuration reload, a palette preview and a language swap, shows on the status line at the next frame.
/// </summary>
public sealed class StatusLineRebuildTests
{
    [Fact]
    public void ACommandThatChangesTheSessionShowsTheToolChosen( )
    {
        var s = Start( );
        Assert.DoesNotContain( "Highlighter", Line( s ).Text, StringComparison.Ordinal );

        s.Command( CommandNames.EnterHighlighterMode );

        Assert.Contains( "Highlighter", Line( s ).Text, StringComparison.Ordinal );
    }

    [Fact]
    public void ACommandThatChangesTheToolsShowsTheEraserChosen( )
    {
        var s = Start( );
        s.Command( CommandNames.EnterObjectEraserMode );
        Assert.DoesNotContain( "Pixel", Line( s ).Text, StringComparison.Ordinal );

        s.Command( CommandNames.EraserModePixel );

        Assert.Contains( "Pixel", Line( s ).Text, StringComparison.Ordinal );
    }

    [Fact]
    public void AConfigurationReloadShowsTheSegmentItTurnsOn( )
    {
        var s = Start( );
        var config = s.App.State.Config;
        Assert.DoesNotContain( "Wayscriber", Line( s ).Text, StringComparison.Ordinal );

        s.App.ApplyConfiguration( config with { Overlay = config.Overlay with { ShowStatusAbout = true } } );

        Assert.Contains( "Wayscriber", Line( s ).Text, StringComparison.Ordinal );
    }

    [Fact]
    public void APalettePreviewMovesTheLineToThePositionItPreviews( )
    {
        var s = Start( );
        var before = Node( s ).Bounds;

        s
            .Command( PaletteCommandNames.StatusPosition )
            .Key( TestKeys.End );

        Assert.NotEqual( before.Top, Node( s ).Bounds.Top );
    }

    [Fact]
    public void ALanguageSwapShowsTheNewText( )
    {
        var s = Start( );

        s.App.ApplyConfiguration( s.App.State.Config, PseudoLocale.Text );

        Assert.Contains( PseudoLocale.Expand( "Help" ), Line( s ).Text, StringComparison.Ordinal );
    }

    private static Scenario Start( ) => Scenario.Start( new AppConfig { Overlay = new( ) { AnimatePalette = false } }, size: new( 1600, 900 ) );

    private static DisplayNode Node( Scenario s ) => s.App.Build( ).Single( node => node.Key.Owner == TestNodeNames.Status );

    private static StatusVisual Line( Scenario s ) => Assert.IsType<StatusVisual>( Node( s ).Payload );
}
