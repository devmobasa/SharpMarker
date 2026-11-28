using SharpMarker.Config;
using Daemon = SharpMarker.App.Tests.DaemonControlTests.Daemon;

namespace SharpMarker.App.Tests;

public sealed class MonitorSwitchApplicationTests
{
    [Fact]
    public void SwitchesCountConnectedOutputsEvenWhenOnlyOneRoleParticipates( )
    {
        using var daemon = new Daemon( outputs: 2, prepare: ( _, store ) =>
        {
            var config = store.Load( ).Config;
            var monitors = new MonitorsConfig { Roles = [new( ) { Name = "Only", Output = "TEST" }] };
            Assert.True( store.Save( config with { Overlay = config.Overlay with { UseSeveralMonitors = true, Monitors = monitors } } ).Success );
        } );

        daemon.ShowThroughApplication( );
        daemon.PumpUntilShown( );
        Assert.Equal( 1, daemon.Overlay!.MonitorCount );
        Assert.Equal( 2, daemon.Controller.State.ConnectedOutputCount );
        Assert.Equal( 1, daemon.Controller.State.OutputCount );
        Assert.False( daemon.Controller.Availability( CommandNames.FocusNextOutput ).Available );
        Assert.True( daemon.Controller.Availability( PaletteCommandNames.MultiMonitor ).Available );
        Assert.True( daemon.Controller.Availability( PaletteCommandNames.UseSeveralMonitors ).Available );
        Assert.True( daemon.Controller.Availability( PaletteCommandNames.PagePerMonitor ).Available );
    }

    [Theory]
    [InlineData( false, false )]
    [InlineData( false, true )]
    [InlineData( true, false )]
    [InlineData( true, true )]
    public void SeveralMonitorsSwitchAndSettingsBothChangeOnlyTheNextShowing( bool palette, bool initiallyAcross )
    {
        ConfigurationStore? store = null;
        using var daemon = new Daemon( outputs: 2, prepare: ( _, configuration ) =>
        {
            store = configuration;
            var config = configuration.Load( ).Config;
            Assert.True( configuration.Save( config with { Overlay = config.Overlay with { UseSeveralMonitors = initiallyAcross } } ).Success );
        } );

        daemon.ShowThroughApplication( );
        daemon.PumpUntilShown( );
        var overlay = daemon.Overlay!;
        Assert.Equal( initiallyAcross ? 2 : 1, overlay.MonitorCount );
        daemon.DrainUntil( ( ) => daemon.SettingsWritten );
        var config = daemon.Controller.State.Config;
        if ( palette )
        {
            daemon.Run( daemon.Controller.Execute( PaletteCommandNames.UseSeveralMonitors, !initiallyAcross ) );
            daemon.DrainUntil( ( ) => daemon.SettingsWritten );
        }
        else
        {
            Assert.True( store!.Save( config with { Overlay = config.Overlay with { UseSeveralMonitors = !initiallyAcross } } ).Success );
            daemon.Handle( new ConfigChanged( store.Load( ) ) );
        }

        Assert.Equal( !initiallyAcross, store!.Load( ).Config.Overlay.UseSeveralMonitors );
        Assert.Same( overlay, daemon.Overlay );
        Assert.Equal( initiallyAcross ? 2 : 1, overlay.MonitorCount );
        daemon.Hide( );
        daemon.ShowThroughApplication( );
        daemon.PumpUntilShown( );
        Assert.Equal( initiallyAcross ? 1 : 2, daemon.Overlay!.MonitorCount );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void MultiMonitorAndPageSwitchesApplyLiveAsSettingsDo( bool palette )
    {
        ConfigurationStore? store = null;
        using var daemon = new Daemon( outputs: 2, prepare: ( _, configuration ) =>
        {
            store = configuration;
            var config = configuration.Load( ).Config;
            Assert.True( configuration.Save( config with { Overlay = config.Overlay with { UseSeveralMonitors = true } } ).Success );
        } );

        daemon.ShowThroughApplication( );
        daemon.PumpUntilShown( );
        daemon.DrainUntil( ( ) => daemon.SettingsWritten );
        var overlay = daemon.Overlay!;
        var role = daemon.Controller.State.Config.Overlay.Monitors.Roles[1].Name;
        daemon.Run( daemon.Controller.Execute( CommandNames.NewScene ) );
        var ownPage = daemon.Controller.ActivePage;
        daemon.Controller.BindView( role, ownPage );
        daemon.Run( daemon.Controller.Execute( CommandNames.PreviousScene ) );
        Assert.Null( Assert.Single( overlay.OtherMonitorViews ).Page );

        // Both directions read the changed settings through the existing showing, with no host replacement.
        foreach ( var enabled in new[] { true, false } )
        {
            if ( palette )
            {
                daemon.Run( daemon.Controller.Execute( PaletteCommandNames.MultiMonitor ) );
                daemon.Run( daemon.Controller.Execute( PaletteCommandNames.PagePerMonitor ) );
                daemon.DrainUntil( ( ) => daemon.SettingsWritten );
            }
            else
            {
                var config = daemon.Controller.State.Config;
                var changed = config.Overlay with { MultiMonitor = !enabled, PagePerMonitor = enabled };
                Assert.True( store!.Save( config with { Overlay = changed } ).Success );
                daemon.Handle( new ConfigChanged( store.Load( ) ) );
            }

            Assert.Same( overlay, daemon.Overlay );
            Assert.Equal( !enabled, daemon.Controller.Availability( CommandNames.FocusNextOutput ).Available );
            Assert.Equal( enabled ? ownPage : null, Assert.Single( overlay.OtherMonitorViews ).Page );
            var saved = store!.Load( ).Config.Overlay;
            Assert.Equal( !enabled, saved.MultiMonitor );
            Assert.Equal( enabled, saved.PagePerMonitor );
            Assert.True( saved.UseSeveralMonitors );
        }
    }
}
