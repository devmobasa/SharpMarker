using System.Collections.Immutable;
using System.Text.Json;
using SharpMarker.App;
using SharpMarker.Config;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.App.Tests;

[Collection( "Native overlay" )]
public sealed class HighlightRingSizePersistenceTests
{
    [Fact]
    public void UnrelatedSettingsReloadKeepsThePendingStepForShutdown( )
    {
        ConfigurationStore? store = null;
        using var daemon = new DaemonControlTests.Daemon( prepare: ( _, config ) => store = config );
        var configStore = Assert.IsType<ConfigurationStore>( store );

        daemon.Run( daemon.Controller.Execute( CommandNames.ToggleHighlightPointer ) );
        var step = daemon.Controller.Execute( CommandNames.IncreaseThickness );
        Assert.Empty( step.Effects.OfType<SaveConfiguration>( ) );

        var saved = configStore.Load( ).Config;
        Assert.True( configStore.Save( saved with { Drawing = saved.Drawing with { FontSize = 30 } } ).Success );
        daemon.Handle( new ConfigChanged( configStore.Load( ) ) );

        Assert.Equal( 30, daemon.Controller.State.Config.Drawing.FontSize );
        Assert.Equal( 56, daemon.Controller.State.Config.ClickHighlight.Radius );
        Assert.Equal( 48, configStore.Load( ).Config.ClickHighlight.Radius );

        var shutdown = daemon.Controller.PrepareShutdown( );
        Assert.Equal( 56, Assert.Single( shutdown.Effects.OfType<SaveConfiguration>( ) ).Config.ClickHighlight.Radius );
        daemon.Run( shutdown );
        daemon.DrainUntil( ( ) => daemon.SettingsWritten && configStore.Load( ).Config.ClickHighlight.Radius == 56 );
        Assert.Equal( 30, configStore.Load( ).Config.Drawing.FontSize );
    }

    [Fact]
    public void FillingMonitorRolesSavesThePendingStepInTheSameWrite( )
    {
        ConfigurationStore? store = null;
        using var daemon = new DaemonControlTests.Daemon( outputs: 2, prepare: ( _, config ) =>
        {
            store = config;
            var saved = config.Load( ).Config;
            Assert.True( config.Save( saved with { Overlay = saved.Overlay with { UseSeveralMonitors = true } } ).Success );
        } );

        var configStore = Assert.IsType<ConfigurationStore>( store );
        daemon.ShowThroughApplication( );
        daemon.PumpUntilShown( );
        daemon.DrainUntil( ( ) => daemon.SettingsWritten && !configStore.Load( ).Config.Overlay.Monitors.Roles.IsEmpty );

        var config = configStore.Load( ).Config;
        var monitors = config.Overlay.Monitors with { Roles = [], IncludeNew = false };
        Assert.True( configStore.Save( config with { Overlay = config.Overlay with { Monitors = monitors } } ).Success );
        daemon.Handle( new ConfigChanged( configStore.Load( ) ) );

        daemon.Run( daemon.Controller.Execute( CommandNames.ToggleHighlightPointer ) );
        var step = daemon.Controller.Execute( CommandNames.IncreaseThickness );
        Assert.Empty( step.Effects.OfType<SaveConfiguration>( ) );

        ImmutableArray<ConnectedMonitor> connected =
        [
            new( 1, "TEST", null, null, new( 0, 0, 800, 600 ) ),
            new( 2, "TEST-2", null, null, new( 800, 0, 1600, 600 ) ),
            new( 3, "TEST-3", null, null, new( 1600, 0, 2400, 600 ) )
        ];

        ShowingInternals.Invoke( daemon.Showing, "ArrangeMonitors", connected );
        daemon.DrainUntil( ( ) => daemon.SettingsWritten && configStore.Load( ).Config.Overlay.Monitors.Roles.Length == 3 );

        Assert.Equal( 56, configStore.Load( ).Config.ClickHighlight.Radius );
        Assert.Empty( daemon.Controller.PrepareShutdown( ).Effects.OfType<SaveConfiguration>( ) );
    }

    [Fact]
    public void ShutdownSavesTheFinalStepAndWatcherReloadKeepsIt( )
    {
        ConfigurationStore? store = null;
        using var daemon = new DaemonControlTests.Daemon( prepare: ( _, config ) => store = config );

        var configStore = Assert.IsType<ConfigurationStore>( store );
        daemon.Run( daemon.Controller.Execute( CommandNames.ToggleHighlightPointer ) );
        var first = daemon.Controller.Execute( CommandNames.IncreaseThickness );
        var second = daemon.Controller.Execute( CommandNames.IncreaseThickness );

        Assert.Empty( first.Effects.OfType<SaveConfiguration>( ) );
        Assert.Empty( second.Effects.OfType<SaveConfiguration>( ) );
        Assert.Equal( 64, daemon.Controller.State.Config.ClickHighlight.Radius );
        Assert.Equal( 48, configStore.Load( ).Config.ClickHighlight.Radius );

        var shutdown = daemon.Controller.PrepareShutdown( );
        Assert.Equal( 64, Assert.Single( shutdown.Effects.OfType<SaveConfiguration>( ) ).Config.ClickHighlight.Radius );
        daemon.Run( shutdown );
        daemon.DrainUntil( ( ) => daemon.SettingsWritten && daemon.Settings.Loaded.Config.ClickHighlight.Radius == 64 );

        using var json = JsonDocument.Parse( File.ReadAllText( configStore.WritePath ) );
        Assert.Equal( 64, json.RootElement.GetProperty( "clickHighlight" ).GetProperty( "radius" ).GetSingle( ) );
        daemon.Handle( new ConfigChanged( configStore.Load( ) ) );
        Assert.Equal( 64, daemon.Controller.State.Config.ClickHighlight.Radius );

        var saved = configStore.Load( ).Config;
        Assert.True( configStore.Save( saved with { Drawing = saved.Drawing with { FontSize = 30 } } ).Success );
        daemon.Handle( new ConfigChanged( configStore.Load( ) ) );

        Assert.Equal( 30, daemon.Controller.State.Config.Drawing.FontSize );
        Assert.Equal( 64, daemon.Controller.State.Config.ClickHighlight.Radius );
    }
}
