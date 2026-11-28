using System.Runtime.Versioning;
using SharpMarker.App;
using SharpMarker.Services.Integration;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

/// <summary>
/// A desktop worker that fails with an exception nobody listed still answers: the update check, Copy debug info and background setup
/// each end and say they failed, instead of staying "running" until the daemon restarts.
/// </summary>
[Collection( "Native overlay" )]
public sealed class DesktopWorkerFailureTests
{
    private const string Notifier = "printf '%s\\n' \"$*\" >> \"$0.calls\"\n";

    [Fact]
    [SupportedOSPlatform( "linux" )]
    public void AnUpdateCheckThatThrowsEndsAndAnotherCanStart( )
    {
        using var notifier = new StandInTool( Notifier );
        var tools = TestDesktopTools.Create( ) with
        {
            Notifier = notifier.Path,
            UpdateBundle = notifier.Folder,
            UpdateHttp = ( ) => new HttpClient( new ThrowingFeed( ) )
        };

        using var daemon = new DaemonControlTests.Daemon( tools: tools );

        daemon.CheckUpdates( manual: true );
        daemon.DrainUntil( ( ) => !daemon.Desktop.CheckingUpdates && notifier.Calls( ).Length > 0 );
        daemon.CheckUpdates( manual: true );

        Assert.True( daemon.Desktop.CheckingUpdates );
        daemon.DrainUntil( ( ) => !daemon.Desktop.CheckingUpdates );
    }

    [Fact]
    [SupportedOSPlatform( "linux" )]
    public void ACopyOfDebugInfoThatThrowsSaysItWasNotCopied( )
    {
        using var notifier = new StandInTool( Notifier );
        using var daemon = new DaemonControlTests.Daemon( tools: TestDesktopTools.Create( ) with { Notifier = notifier.Path },
            debugInfo: _ => Task.FromException<SharpMarker.Services.Diagnostics.DoctorReport>( new NotSupportedException( "No report here." ) ) );

        daemon.Handle( new TrayRequested( new( "copy_debug_info" ) ) );
        daemon.DrainUntil( ( ) => notifier.Calls( ).Length > 0 );

        Assert.Contains( "Debug info could not be copied to the clipboard", File.ReadAllText( notifier.Path + ".calls" ), StringComparison.Ordinal );
    }

    [Fact]
    public void ABackgroundSetupThatThrowsReportsItsFailure( )
    {
        using var daemon = new DaemonControlTests.Daemon( launch: ["--active"],
            backgroundSetup: _ => Task.FromException<SetupResult>( new NotSupportedException( "No user units here." ) ) );

        daemon.ShowThroughApplication( );
        daemon.PumpUntilShown( );
        daemon.Handle( new OnboardingFound( new( ) { Step = 5 } ) );
        daemon.Run( daemon.Controller.Handle( new KeyEvent( 0, KeyCode.Y, "", true, false, Modifiers.None ) ) );
        daemon.Run( daemon.Controller.Handle( new KeyEvent( 1, KeyCode.Y, "", true, false, Modifiers.None ) ) );
        daemon.DrainUntil( ( ) => BackgroundMessage( daemon ) is not null );

        Assert.Contains( "could not be enabled", BackgroundMessage( daemon ) );
    }

    private static string? BackgroundMessage( DaemonControlTests.Daemon daemon ) => daemon.Controller
        .Build( )
        .Where( node => node.Key.Owner == "background-mode-toast:label" )
        .Select( node => (( WidgetVisual ) node.Payload).Label )
        .SingleOrDefault( );

    /// <summary>A release feed whose client fails in a way the feed's own catch does not list.</summary>
    private sealed class ThrowingFeed : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync( HttpRequestMessage request, CancellationToken cancellationToken ) =>
            Task.FromException<HttpResponseMessage>( new NotSupportedException( "No feed here." ) );
    }
}
