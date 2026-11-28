using System.Runtime.Versioning;
using SharpMarker.App;
using SharpMarker.Config;
using SharpMarker.Services.Processes;
using SharpMarker.Services.Tray;
using SharpMarker.Services.Updates;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

public sealed partial class DaemonControlTests
{
    private const string OtherMain = "2222222222222222222222222222222222222222";

    [Fact]
    [SupportedOSPlatform( "linux" )]
    public void TheTrayCheckWhileHiddenReportsThroughANotification( )
    {
        using var git = new StandInTool( $"printf 'call\\n' >> \"$0.calls\"\nprintf '{OtherMain}\\trefs/heads/main\\n'\n" );
        using var notifier = new StandInTool( "printf '%s\\n' \"$*\" >> \"$0.calls\"\n" );
        using var daemon = UpdateDaemon( git, notifier, automatic: false );

        daemon.Handle( new TrayRequested( new( "check_updates" ) ) );
        daemon.DrainUntil( ( ) => notifier.Calls( ).Length > 0 );

        Assert.Contains( "An update is available: main is at 2222222", File.ReadAllText( notifier.Path + ".calls" ), StringComparison.Ordinal );
        Assert.Null( daemon.Overlay );
    }

    [Fact]
    [SupportedOSPlatform( "linux" )]
    public void AutomaticChecksAreRateLimitedAndAnnounceEachMainRevisionOnce( )
    {
        using var git = new StandInTool( $"printf 'call\\n' >> \"$0.calls\"\nprintf '{OtherMain}\\trefs/heads/main\\n'\n" );
        using var notifier = new StandInTool( "printf '%s\\n' \"$*\" >> \"$0.calls\"\n" );
        using var daemon = UpdateDaemon( git, notifier, automatic: true );
        var record = Path.Combine( (( AppPaths ) daemon.Field( "_paths" )!).StateDirectory, "update-check" );

        daemon.CheckUpdates( manual: false );
        daemon.DrainUntil( ( ) => notifier.Calls( ).Length > 0 && File.Exists( record ) );
        daemon.CheckUpdates( manual: false );
        Assert.Single( File.ReadAllLines( git.Path + ".calls" ) );

        File.WriteAllText( record, "0\n" + OtherMain );
        daemon.Desktop.ForgetUpdateRecord( );
        daemon.CheckUpdates( manual: false );
        // A load that races the worker replacing the record reads no time; the wait goes on until one is read.
        daemon.DrainUntil( ( ) => File.ReadAllLines( git.Path + ".calls" )
                                      .Length ==
                                  2 &&
                                  UpdateCheckRecord.Load( record )
                                      .Checked is { Year: > 1970 } );

        Assert.Single( File.ReadAllLines( notifier.Path + ".calls" ) );
        Assert.Equal( OtherMain, UpdateCheckRecord.Load( record )
            .Announced );
    }

    /// <summary>
    /// The check's record is published, with its fsync, on the settings worker. The owner, which may be drawing when a check answers,
    /// only decides what the record says: with the settings worker held, handling the answer writes nothing.
    /// </summary>
    [Fact]
    [SupportedOSPlatform( "linux" )]
    public void TheCheckRecordIsWrittenOffTheOwnerThread( )
    {
        using var git = new StandInTool( $"printf '{OtherMain}\\trefs/heads/main\\n'\n" );
        using var notifier = new StandInTool( "printf '%s\\n' \"$*\" >> \"$0.calls\"\n" );
        using var daemon = UpdateDaemon( git, notifier, automatic: true );
        var record = Path.Combine( (( AppPaths ) daemon.Field( "_paths" )!).StateDirectory, "update-check" );
        var held = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        daemon.Settings.QueueSettingsWork( ( ) => held.Task.Wait( ) );

        daemon.Handle( new UpdateChecked( new( new FixedWorkerNotice( WorkerNoticeId.UpdateNoMain ) ), Manual: false ) );

        Assert.False( File.Exists( record ) );
        held.SetResult( );
        daemon.DrainUntil( ( ) => File.Exists( record ) );
    }

    /// <param name="helper">The desktop helper links open with, beside <paramref name="bus"/>; the real ones when omitted.</param>
    [SupportedOSPlatform( "linux" )]
    internal static Daemon UpdateDaemon( StandInTool git, StandInTool notifier, bool automatic, HttpMessageHandler? feed = null, DesktopHelper? helper = null,
        string? bus = null )
    {
        // The notifier's private folder doubles as the release bundle that records the checkout.
        var bundle = notifier.Folder;
        File.WriteAllText( Path.Combine( bundle, UpdateCheck.CheckoutFile ), git.Folder );
        var tools = TestDesktopTools.Create( ) with
        {
            Git = git.Path,
            Notifier = notifier.Path,
            UpdateBundle = bundle,
            UpdateHttp = ( ) => new HttpClient( feed ?? new MissingFeed( ) )
        };

        if ( helper is not null )
        {
            tools = tools with { DesktopBus = bus, Helper = helper };
        }

        var daemon = new Daemon( tools: tools );
        var config = daemon.Settings.Config;
        daemon.Settings.Adopt( config with { Daemon = config.Daemon with { UpdateCheck = automatic } } );

        return daemon;
    }

    private sealed class MissingFeed : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync( HttpRequestMessage request, CancellationToken cancellationToken ) =>
            Task.FromResult( new HttpResponseMessage( System.Net.HttpStatusCode.NotFound ) );
    }
}
