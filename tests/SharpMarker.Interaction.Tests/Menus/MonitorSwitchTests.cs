using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>Monitor switches save authored settings, keep their neighbours and explain when the setting applies.</summary>
public sealed class MonitorSwitchTests
{
    public static TheoryData<string, bool, string, string, string, string> Switches => new( )
    {
        {
            PaletteCommandNames.MultiMonitor, false, "Allow switching monitors", "Disable monitor switching",
            "Switching monitors allowed", "Switching monitors disabled"
        },
        { PaletteCommandNames.MultiMonitor, true, "允许切换显示器", "禁止切换显示器", "已允许切换显示器", "已禁止切换显示器" },
        {
            PaletteCommandNames.PagePerMonitor, false, "Choose pages separately on each monitor", "Share one canvas across monitors",
            "Choose pages separately on each monitor", "One shared canvas across monitors"
        },
        { PaletteCommandNames.PagePerMonitor, true, "在每个显示器上分别选择页面", "跨显示器共用一个画布", "在每个显示器上分别选择页面", "跨显示器共用一个画布" }
    };

    [Theory]
    [MemberData( nameof( Switches ) )]
    public void PaletteSavesBothDirectionsWithLocalizedLabelsAndNotices(
        string command, bool chinese, string onLabel, string offLabel, string onNotice, string offNotice )
    {
        var s = Start( chinese );
        if ( command == PaletteCommandNames.PagePerMonitor )
        {
            var config = s.App.State.Config;
            s.App.ApplyConfiguration( config with { Overlay = config.Overlay with { UseSeveralMonitors = true } } );
        }

        var before = s.App.State.Config;
        var expected = Changed( before, command, true );

        Choose( s, onLabel );

        Assert.Equal( expected, Assert.Single( s.Effects.OfType<SaveConfiguration>( ) ).Config );
        Assert.Equal( expected, s.App.State.Config );
        Assert.Equal( onNotice, s.App.State.Notices.Text );
        Assert.DoesNotContain( TestSurfaceNames.Palette, s.Surfaces );
        s.Effects.Clear( );

        Choose( s, offLabel, pointer: true );

        var restored = Changed( expected, command, false );
        Assert.Equal( restored, Assert.Single( s.Effects.OfType<SaveConfiguration>( ) ).Config );
        Assert.Equal( restored, s.App.State.Config );
        Assert.Equal( offNotice, s.App.State.Notices.Text );
    }

    [Theory]
    [InlineData( false, true, "Choose pages separately on each monitor · applies when drawing across monitors" )]
    [InlineData( false, false, "One shared canvas across monitors · applies when drawing across monitors" )]
    [InlineData( true, true, "在每个显示器上分别选择页面 · 跨显示器绘图时生效" )]
    [InlineData( true, false, "跨显示器共用一个画布 · 跨显示器绘图时生效" )]
    public void PageChoiceIsSavedWhileSeveralMonitorsIsOff( bool chinese, bool enable, string notice )
    {
        var s = Start( chinese );
        var config = s.App.State.Config;
        s.App.ApplyConfiguration( config with { Overlay = config.Overlay with { UseSeveralMonitors = false, PagePerMonitor = !enable } } );

        s.Command( PaletteCommandNames.PagePerMonitor );

        var saved = Assert.Single( s.Effects.OfType<SaveConfiguration>( ) ).Config;
        Assert.Equal( enable, saved.Overlay.PagePerMonitor );
        Assert.False( saved.Overlay.UseSeveralMonitors );
        Assert.False( saved.Overlay.MultiMonitor );
        Assert.Equal( notice, s.App.State.Notices.Text );
    }

    [Theory]
    [InlineData( PaletteCommandNames.MultiMonitor, false, "Allow switching monitors" )]
    [InlineData( PaletteCommandNames.MultiMonitor, true, "允许切换显示器" )]
    [InlineData( PaletteCommandNames.UseSeveralMonitors, false, "Drawing area ›" )]
    [InlineData( PaletteCommandNames.UseSeveralMonitors, true, "绘图范围 ›" )]
    [InlineData( PaletteCommandNames.PagePerMonitor, false, "Choose pages separately on each monitor" )]
    [InlineData( PaletteCommandNames.PagePerMonitor, true, "在每个显示器上分别选择页面" )]
    public void OneMonitorKeepsTheRowUnavailableAndCannotSave( string command, bool chinese, string onLabel )
    {
        var s = Start( chinese );
        s.App.ConfigureOutputs( "A", 1 );
        if ( command == PaletteCommandNames.PagePerMonitor )
        {
            var config = s.App.State.Config;
            s.App.ApplyConfiguration( config with { Overlay = config.Overlay with { UseSeveralMonitors = true } } );
        }

        var before = s.App.State.Config;
        var reason = chinese ? "需要另一个显示器" : "Needs a second monitor";

        s
            .Command( CommandNames.OpenCommandPalette )
            .Text( onLabel );
        var row = Rows( s ).Single( row => row.Label == onLabel );
        Assert.False( row.Enabled );
        var hint = ( WidgetVisual ) s.App
            .Build( )
            .Single( node => node.Key.Owner == "palette:hint" ).Payload;
        Assert.Contains( reason, hint.Label, StringComparison.Ordinal );
        Assert.Equal( reason, s.App.Availability( command ).Text );
        s.Key( TestKeys.Enter );
        Assert.Same( before, s.App.State.Config );
        s.Command( command );
        Assert.Same( before, s.App.State.Config );
        Assert.Empty( s.Effects.OfType<SaveConfiguration>( ) );

        // An on setting is also unavailable: one monitor cannot silently turn it off.
        s.Key( TestKeys.Escape );
        s.App.ApplyConfiguration( Changed( before, command, true ) );
        var enabledConfig = s.App.State.Config;
        var definition = s.App.Commands.Get( command );
        var offLabel = definition.Toggle?.WhileOn ?? definition.Label;
        s
            .Command( CommandNames.OpenCommandPalette )
            .Text( offLabel );
        Assert.False( Rows( s ).Single( row => row.Label == offLabel ).Enabled );
        s
            .Key( TestKeys.Enter )
            .Command( command );
        Assert.Same( enabledConfig, s.App.State.Config );
        Assert.Empty( s.Effects.OfType<SaveConfiguration>( ) );

        // Reconnecting makes the same saved switch available without reopening the app.
        s.App.ConfigureOutputs( "A", 2 );
        Assert.True( s.App.Availability( command ).Available );
        Assert.True( Rows( s ).Single( row => row.Label == offLabel ).Enabled );

        s.App.ConfigureOutputs( "A", 1 );
        Assert.False( Rows( s ).Single( row => row.Label == offLabel ).Enabled );
    }

    [Theory]
    [InlineData( PaletteCommandNames.MultiMonitor )]
    [InlineData( PaletteCommandNames.UseSeveralMonitors )]
    [InlineData( PaletteCommandNames.PagePerMonitor )]
    public void AConnectedMonitorLeftOutOfTheCanvasStillEnablesTheSwitch( string command )
    {
        var s = Start( false );
        s.App.ConfigureOutputs( "A", 1, connectedCount: 2 );

        Assert.True( s.App.Availability( command ).Available );
        Assert.False( s.App.Availability( CommandNames.FocusNextOutput ).Available );
        s.Command( command );
        if ( command == PaletteCommandNames.UseSeveralMonitors )
        {
            s.Text( "Across selected monitors" ).Key( TestKeys.Enter );
        }

        Assert.Single( s.Effects.OfType<SaveConfiguration>( ) );
    }

    [Theory]
    [InlineData( "monitor" )]
    [InlineData( "multi" )]
    [InlineData( "several" )]
    [InlineData( "page" )]
    [InlineData( "screens" )]
    [InlineData( "displays" )]
    [InlineData( "across" )]
    [InlineData( "all" )]
    [InlineData( "显示器" )]
    [InlineData( "多" )]
    [InlineData( "页面" )]
    [InlineData( "屏幕" )]
    public void BothLanguagesFindAllThreeSwitchesByTheMonitorKeywords( string query )
    {
        foreach ( var chinese in new[] { false, true } )
        {
            var s = Start( chinese );
            var commands = s.App.Commands.Search( query ).Select( command => command.Name ).ToArray( );
            Assert.Contains( PaletteCommandNames.MultiMonitor, commands );
            Assert.Contains( PaletteCommandNames.UseSeveralMonitors, commands );
            Assert.Contains( PaletteCommandNames.PagePerMonitor, commands );
        }
    }

    [Theory]
    [InlineData( PaletteCommandNames.MultiMonitor, "multiMonitor" )]
    [InlineData( PaletteCommandNames.UseSeveralMonitors, "useSeveralMonitors" )]
    [InlineData( PaletteCommandNames.PagePerMonitor, "pagePerMonitor" )]
    public void ShowInSettingsTargetsTheExistingFieldWithoutSaving( string command, string field )
    {
        var s = Start( false );
        if ( command == PaletteCommandNames.PagePerMonitor )
        {
            var config = s.App.State.Config;
            s.App.ApplyConfiguration( config with { Overlay = config.Overlay with { UseSeveralMonitors = true } } );
        }

        s
            .Command( CommandNames.OpenCommandPalette )
            .Text( s.App.Commands.Get( command ).Label )
            .Key( TestKeys.CtrlComma );

        Assert.Equal( new( "overlay", field ), Assert.Single( s.Effects.OfType<LaunchConfigurator>( ) ).Field );
        Assert.Empty( s.Effects.OfType<SaveConfiguration>( ) );
    }

    private static Scenario Start( bool chinese )
    {
        var config = new AppConfig { Overlay = new( ) { AnimatePalette = false, MultiMonitor = false } };
        var s = Scenario.Start( config, size: new( 1280, 800 ), uiText: chinese ? UiText.SimplifiedChinese : UiText.English );
        s.App.ConfigureOutputs( "A", 2 );

        return s;
    }

    private static AppConfig Changed( AppConfig config, string command, bool enabled ) => config with
    {
        Overlay = command switch
        {
            PaletteCommandNames.MultiMonitor => config.Overlay with { MultiMonitor = enabled },
            PaletteCommandNames.UseSeveralMonitors => config.Overlay with { UseSeveralMonitors = enabled },
            _ => config.Overlay with { PagePerMonitor = enabled }
        }
    };

    private static void Choose( Scenario s, string label, bool pointer = false )
    {
        s
            .Command( CommandNames.OpenCommandPalette )
            .Text( label );
        Assert.True( Rows( s ).Single( row => row.Label == label ).Enabled );

        if ( pointer )
        {
            var target = s.App
                .Build( )
                .Single( node => node.Key.Owner == TestNodeNames.PaletteRow && node.Payload is WidgetVisual row && row.Label == label );
            var center = target.Bounds.Center;
            s
                .Press( center.X, center.Y )
                .Release( );
        }
        else
        {
            s.Key( TestKeys.Enter );
        }
    }

    private static IEnumerable<WidgetVisual> Rows( Scenario s ) => s.App
        .Build( )
        .Where( node => node.Key.Owner == TestNodeNames.PaletteRow )
        .Select( node => node.Payload )
        .OfType<WidgetVisual>( );
}
