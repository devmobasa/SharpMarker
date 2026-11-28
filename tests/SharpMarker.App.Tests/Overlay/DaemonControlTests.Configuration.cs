using SharpMarker.App;
using SharpMarker.Config;

namespace SharpMarker.App.Tests;

/// <summary>The application keeps one runtime configuration, which its own writes and the overlay's writes both change at once.</summary>
public sealed partial class DaemonControlTests
{
    /// <summary>
    /// The first showing across two monitors fills in their roles and saves them once. Its own save reads back as unchanged and brings no
    /// reload, so the roles must reach the one configuration the next showing and the overlay's own saves read; otherwise every showing
    /// filled and saved them again, and a setting saved from the overlay wrote the roles back as empty.
    /// </summary>
    [Fact]
    public void AShowingAcrossMonitorsSavesItsFilledRolesOnlyOnce( )
    {
        ConfigurationStore? configuration = null;
        using var daemon = new Daemon( outputs: 2, prepare: ( _, store ) =>
        {
            configuration = store;
            var config = store
                .Load( )
                .Config;

            Assert.True( store.Save( config with { Overlay = config.Overlay with { UseSeveralMonitors = true } } ).Success );
        } );

        daemon.ShowThroughApplication( );
        daemon.PumpUntilShown( );
        daemon.DrainUntil( ( ) => daemon.SettingsWritten && !configuration!.Load( ).Config.Overlay.Monitors.Roles.IsEmpty );
        var written = configuration!.Load( ).Version;
        Assert.Equal( 2, daemon.Controller.State.Config.Overlay.Monitors.Roles.Length );
        daemon.Hide( );

        daemon.ShowThroughApplication( );
        daemon.PumpUntilShown( );
        daemon.DrainUntil( ( ) => daemon.SettingsWritten );
        Assert.Equal( written, configuration.Load( ).Version );

        var config = daemon.Controller.State.Config;
        daemon.Dispatch( new SaveConfiguration( config with { Session = config.Session with { AutosaveSeconds = 7 } } ) );
        daemon.DrainUntil( ( ) => daemon.SettingsWritten && configuration.Load( ).Config.Session.AutosaveSeconds == 7 );
        Assert.Equal( 2, configuration.Load( ).Config.Overlay.Monitors.Roles.Length );
    }

    /// <summary>
    /// A setting the overlay changes and saves, such as the autosave interval, reaches the session at once. Its save reads back as unchanged
    /// and brings no reload, so it once reached only the overlay.
    /// </summary>
    [Fact]
    public void ASettingTheOverlaySavesReachesTheSessionAtOnce( )
    {
        using var daemon = new Daemon( save: true );
        var persistence = ( SharpMarker.App.SessionPersistence ) daemon.Field( "_persistence" )!;
        var config = daemon.Controller.State.Config;

        daemon.Dispatch( new SaveConfiguration( config with { Session = config.Session with { AutosaveSeconds = 7 } } ) );

        Assert.Equal( 7, persistence.Settings.AutosaveSeconds );
        daemon.DrainUntil( ( ) => daemon.SettingsWritten );
    }
}
