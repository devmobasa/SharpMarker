using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class DrawingAreaPaletteTests
{
    [Theory]
    [InlineData( false, "Drawing area…", "One monitor at a time", "Across selected monitors", "Applies next time the overlay opens" )]
    [InlineData( true, "绘图范围……", "一次在一个显示器上绘图", "跨所选显示器绘图", "下次打开覆盖层时生效" )]
    public void OpeningTheChooserShowsTheSavedChoiceAndTimingWithoutChangingSettings(
        bool chinese, string title, string single, string across, string timing )
    {
        var s = Start( chinese );
        var before = s.App.State.Config;

        s.Command( CommandNames.OpenCommandPalette ).Text( title ).Key( TestKeys.Enter );

        Assert.Equal( [single, across], Rows( s ).Select( row => row.Label ) );
        Assert.True( Rows( s ).Single( row => row.Label == single ).Checked );
        Assert.All( Rows( s ), row => Assert.Equal( timing, row.Detail ) );
        s.Key( TestKeys.Escape );
        Assert.Same( before, s.App.State.Config );
        Assert.Empty( s.Effects.OfType<SaveConfiguration>( ) );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void ExplicitChoicesSaveOnlyTheDrawingAreaAndNeverToggleTheChosenValue( bool pointer )
    {
        var s = Start( false );
        var before = s.App.State.Config;
        s.Command( PaletteCommandNames.UseSeveralMonitors );
        Choose( s, "Across selected monitors", pointer );

        var saved = Assert.Single( s.Effects.OfType<SaveConfiguration>( ) ).Config;
        Assert.Equal( before with { Overlay = before.Overlay with { UseSeveralMonitors = true } }, saved );
        Assert.Equal( "Across selected monitors · applies next time the overlay opens", s.App.State.Notices.Text );
        s.Effects.Clear( );
        s.Command( PaletteCommandNames.UseSeveralMonitors );
        Assert.True( Rows( s ).Single( row => row.Label == "Across selected monitors" ).Checked );
        s.Key( TestKeys.Enter );
        Assert.True( s.App.State.Config.Overlay.UseSeveralMonitors );
        Assert.Empty( s.Effects.OfType<SaveConfiguration>( ) );

        s.Command( PaletteCommandNames.UseSeveralMonitors );
        Choose( s, "One monitor at a time", pointer );

        var restored = Assert.Single( s.Effects.OfType<SaveConfiguration>( ) ).Config;
        Assert.Equal( before, restored );
        Assert.False( restored.Overlay.MultiMonitor );
        Assert.True( restored.Overlay.PagePerMonitor );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void SeparatePagesAreOfferedOnlyWhenDrawingAcrossMonitors( bool across )
    {
        var s = Start( false );
        var initial = s.App.State.Config;
        s.App.ApplyConfiguration( initial with { Overlay = initial.Overlay with { UseSeveralMonitors = true } } );
        s.Command( CommandNames.OpenCommandPalette ).Text( "Share one canvas across monitors" ).Key( TestKeys.Enter );
        s.Effects.Clear( );

        var config = s.App.State.Config;
        s.App.ApplyConfiguration( config with { Overlay = config.Overlay with { UseSeveralMonitors = across } } );

        s.Command( CommandNames.OpenCommandPalette );

        Assert.Equal( across, Rows( s ).Any( row => row.Label == "Choose pages separately on each monitor" ) );
        s.Text( "Choose pages separately on each monitor" );

        Assert.Equal( across, Rows( s ).Any( row => row.Label == "Choose pages separately on each monitor" ) );
        Assert.Empty( s.Effects.OfType<SaveConfiguration>( ) );
    }

    [Fact]
    public void OneConnectedMonitorExplainsWhyTheDrawingAreaChoiceIsUnavailable( )
    {
        var s = Start( false );
        s.App.ConfigureOutputs( "A", 1 );

        s.Command( CommandNames.OpenCommandPalette ).Text( "Drawing area" );

        Assert.False( Rows( s ).Single( row => row.Label == "Drawing area…" ).Enabled );
        s.Key( TestKeys.Enter );
        Assert.Empty( s.Effects.OfType<SaveConfiguration>( ) );
        Assert.DoesNotContain( Rows( s ), row => row.Label == "Across selected monitors" );
    }

    private static Scenario Start( bool chinese )
    {
        var config = new AppConfig
        {
            Overlay = new( ) { AnimatePalette = false, MultiMonitor = false, PagePerMonitor = true }
        };
        var s = Scenario.Start( config, size: new( 1280, 800 ), uiText: chinese ? UiText.SimplifiedChinese : UiText.English );
        s.App.ConfigureOutputs( "A", 2 );

        return s;
    }

    private static void Choose( Scenario s, string label, bool pointer )
    {
        if ( pointer )
        {
            var node = s.App.Build( ).Single( node => node.Key.Owner == TestNodeNames.PaletteRow && node.Payload is WidgetVisual row && row.Label == label );
            s.Press( node.Bounds.Center.X, node.Bounds.Center.Y ).Release( );
        }
        else
        {
            s.Text( label ).Key( TestKeys.Enter );
        }
    }

    private static IEnumerable<WidgetVisual> Rows( Scenario s ) => s.App
        .Build( )
        .Where( node => node.Key.Owner == TestNodeNames.PaletteRow )
        .Select( node => node.Payload )
        .OfType<WidgetVisual>( )
        .Where( row => row.Kind == WidgetKind.Command );
}
