using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// The zoom pill keeps its measure and its nodes until the chrome revision, the zoom or an input of its own changes. Each way the state
/// changes, a command, a configuration reload, a palette preview and a language swap, shows on the pill at the next frame.
/// </summary>
public sealed class ZoomPillRebuildTests
{
    [Fact]
    public void ACommandThatZoomsShowsTheNewZoom( )
    {
        var s = Start( );
        var before = Visual( s, "zoom-pill:value" ).Label;

        s.Command( CommandNames.ZoomIn );

        Assert.NotEqual( before, Visual( s, "zoom-pill:value" ).Label );
    }

    [Fact]
    public void AConfigurationReloadMeasuresThePillAgain( )
    {
        var s = Start( );
        var config = s.App.State.Config;
        var before = Node( s, "zoom-pill" ).Bounds.Width;

        s.App.ApplyConfiguration( config with { Overlay = config.Overlay with { ZoomPillPadding = config.Overlay.ZoomPillPadding + 8 } } );

        Assert.True( Node( s, "zoom-pill" ).Bounds.Width > before );
    }

    [Fact]
    public void APalettePreviewMovesThePillToThePositionItPreviews( )
    {
        var s = Start( );
        var before = Node( s, "zoom-pill" ).Bounds;

        s
            .Command( PaletteCommandNames.ZoomPosition )
            .Key( TestKeys.Home );

        Assert.NotEqual( before, Node( s, "zoom-pill" ).Bounds );
    }

    [Fact]
    public void ALanguageSwapShowsTheNewText( )
    {
        var s = Start( );

        s.App.ApplyConfiguration( s.App.State.Config, PseudoLocale.Text );

        Assert.Equal( PseudoLocale.Expand( "Reset" ), Visual( s, "zoom-pill:reset" ).Label );
    }

    private static Scenario Start( ) => Scenario.Start( new AppConfig { Overlay = new( ) { AnimatePalette = false } }, size: new( 1600, 900 ) );

    private static DisplayNode Node( Scenario s, string owner ) => s.App.Build( ).Single( node => node.Key.Owner == owner );

    private static WidgetVisual Visual( Scenario s, string owner ) => Assert.IsType<WidgetVisual>( Node( s, owner ).Payload );
}
