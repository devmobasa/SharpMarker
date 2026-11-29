using System.Net;
using System.Runtime.Versioning;
using SharpMarker.App;
using SharpMarker.Config;
using SharpMarker.Services.Updates;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

public sealed partial class DaemonControlTests
{
    [Fact]
    [SupportedOSPlatform( "linux" )]
    public void AutomaticFeedChecksAnnounceOnceAcrossCacheReloads( )
    {
        using var git = new StandInTool( "exit 93" );
        using var notifier = new StandInTool( "printf '%s\\n' \"$*\" >> \"$0.calls\"\n" );
        var feed = new PublishedFeed( );
        using var daemon = UpdateDaemon( git, notifier, automatic: true, feed );
        var record = Path.Combine( (( AppPaths ) daemon.Field( "_paths" )!).StateDirectory, "update-check" );

        daemon.CheckUpdates( manual: false );
        daemon.DrainUntil( ( ) => notifier.Calls( ).Length > 0 && !daemon.Desktop.CheckingUpdates && daemon.SettingsWritten );
        Assert.Contains( "https://github.com/devmobasa/SharpMarker/releases/tag/v0.2.0",
            File.ReadAllText( notifier.Path + ".calls" ), StringComparison.Ordinal );

        File.WriteAllText( record, "0\nrelease:0.2.0" );
        daemon.Desktop.ForgetUpdateRecord( );
        daemon.CheckUpdates( manual: false );
        daemon.DrainUntil( ( ) => !daemon.Desktop.CheckingUpdates && daemon.SettingsWritten );
        Assert.Equal( 2, feed.Calls );
        Assert.Single( File.ReadAllLines( notifier.Path + ".calls" ) );

        feed.Version = "0.3.0";
        File.WriteAllText( record, "0\nrelease:0.2.0" );
        daemon.Desktop.ForgetUpdateRecord( );
        daemon.CheckUpdates( manual: false );
        daemon.DrainUntil( ( ) => notifier.Calls( ).Length == 2 && daemon.SettingsWritten );
        Assert.Equal( "release:0.3.0", UpdateCheckRecord.Load( record ).Announced );
        Assert.Null( daemon.Overlay );
    }

    [Fact]
    [SupportedOSPlatform( "linux" )]
    public void WithNotificationsOffAnAutomaticCheckOnlyListsTheReleaseUntilTheyAreTurnedOn( )
    {
        using var git = new StandInTool( "exit 93" );
        using var notifier = new StandInTool( "printf '%s\\n' \"$*\" >> \"$0.calls\"\n" );
        using var daemon = UpdateDaemon( git, notifier, automatic: true, new PublishedFeed( ) );
        var record = Path.Combine( (( AppPaths ) daemon.Field( "_paths" )!).StateDirectory, "update-check" );
        var config = daemon.Settings.Config;
        daemon.Settings.Adopt( config with { Daemon = config.Daemon with { UpdateNotify = false } } );

        daemon.CheckUpdates( manual: false );
        daemon.DrainUntil( ( ) => !daemon.Desktop.CheckingUpdates && daemon.SettingsWritten );

        Assert.False( notifier.Called( ) );
        Assert.Null( UpdateCheckRecord.Load( record ).Announced );
        Assert.Equal( new AvailableRelease( "0.2.0", "https://github.com/devmobasa/SharpMarker/releases/tag/v0.2.0" ), daemon.Desktop.AvailableRelease );

        daemon.Settings.Adopt( config );
        File.WriteAllText( record, "0\n" );
        daemon.Desktop.ForgetUpdateRecord( );
        daemon.CheckUpdates( manual: false );
        daemon.DrainUntil( ( ) => notifier.Calls( ).Length > 0 && daemon.SettingsWritten );

        Assert.Single( File.ReadAllLines( notifier.Path + ".calls" ) );
        Assert.Equal( "release:0.2.0", UpdateCheckRecord.Load( record ).Announced );
    }

    [Fact]
    [SupportedOSPlatform( "linux" )]
    public void AFailedExplicitFeedCheckSaysWhyAndStillThrottles( )
    {
        using var git = new StandInTool( "exit 93" );
        using var notifier = new StandInTool( "printf '%s\\n' \"$*\" >> \"$0.calls\"\n" );
        using var daemon = UpdateDaemon( git, notifier, automatic: true );
        File.Delete( Path.Combine( notifier.Folder, UpdateCheck.CheckoutFile ) );

        // The settings worker publishes the check record, and may finish after the notice has gone out.
        daemon.CheckUpdates( manual: true );
        daemon.DrainUntil( ( ) => !daemon.Desktop.CheckingUpdates && notifier.Calls( ).Length > 0 && daemon.SettingsWritten );
        var paths = ( AppPaths ) daemon.Field( "_paths" )!;

        Assert.Contains( "Update check skipped:", File.ReadAllText( notifier.Path + ".calls" ), StringComparison.Ordinal );
        Assert.False( UpdateCheckRecord.Load( Path.Combine( paths.StateDirectory, "update-check" ) ).Due( DateTimeOffset.UtcNow, 24 ) );
    }

    [Fact]
    [SupportedOSPlatform( "linux" )]
    public void ReloadedFeedSettingsApplyAndMalformedConfigurationSkipsChecks( )
    {
        using var git = new StandInTool( "exit 93" );
        using var notifier = new StandInTool( "printf '%s\\n' \"$*\" >> \"$0.calls\"\n" );
        var feed = new PublishedFeed { Version = "0.2.0-rc.1" };
        using var daemon = UpdateDaemon( git, notifier, automatic: false, feed );
        var paths = ( AppPaths ) daemon.Field( "_paths" )!;
        var store = new ConfigurationStore( paths );
        var config = store.Load( ).Config;
        config = config with { Daemon = config.Daemon with { UpdateFeedUrl = "https://releases.example/latest.json", UpdateIncludePreReleases = true } };
        Assert.True( store.Save( config ).Success );
        daemon.Handle( new ConfigChanged( store.Load( ) ) );

        daemon.CheckUpdates( manual: true );
        daemon.DrainUntil( ( ) => !daemon.Desktop.CheckingUpdates && notifier.Calls( ).Length > 0 );
        Assert.Equal( "https://releases.example/latest.json", feed.LastUrl );
        Assert.Contains( "0.2.0-rc.1 is available", File.ReadAllText( notifier.Path + ".calls" ), StringComparison.Ordinal );

        File.WriteAllText( store.WritePath, "broken JSON" );
        daemon.Handle( new ConfigChanged( store.Load( ) ) );
        daemon.CheckUpdates( manual: true );
        Assert.Equal( 1, feed.Calls );
    }

    internal sealed class PublishedFeed : HttpMessageHandler
    {
        internal string Version { get; set; } = "0.2.0";

        internal int Calls { get; private set; }

        internal string? LastUrl { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync( HttpRequestMessage request, CancellationToken cancellationToken )
        {
            Calls++;
            LastUrl = request.RequestUri!.AbsoluteUri;
            var document = $$"""
                             {"tag_name":"v{{Version}}","html_url":"https://github.com/devmobasa/SharpMarker/releases/tag/v{{Version}}"}
                             """;

            return Task.FromResult( new HttpResponseMessage( HttpStatusCode.OK ) { Content = new StringContent( document ) } );
        }
    }
}
