using System.Runtime.Versioning;
using SharpMarker.App;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

/// <summary>
/// Work that ends while the overlay is hidden tells its result in a desktop notification. When the notification cannot be shown, the log says
/// why once, and the next showing tells the result.
/// </summary>
[Collection( "Native overlay" )]
[SupportedOSPlatform( "linux" )]
public sealed class HiddenWorkNotificationTests : IDisposable
{
    private const string RecordCall = "printf '%s\\n' \"$*\" >> \"$0.calls\"\n";

    private const string Result = "Saved to Videos/clip.mp4";

    private readonly DirectoryInfo _logs = Directory.CreateTempSubdirectory( "sm-hidden-work-" );

    private string LogPath => Path.Combine( _logs.FullName, "app.log" );

    /// <summary>Every operation the table lets finish hidden, but the update check, which has a notification of its own.</summary>
    public static TheoryData<OperationSlot> FinishingHidden =>
    [
        .. OperationSpecs.All
            .Where( spec => spec.FinishesHidden && spec.Slot != OperationSlot.UpdateCheck )
            .Select( spec => spec.Slot )
    ];

    [Theory]
    [MemberData( nameof( FinishingHidden ) )]
    public async Task HiddenWorkTellsItsResultInOneNotification( OperationSlot slot )
    {
        await using var notifier = new RecordedTool( 1, RecordCall );
        using var daemon = Daemon( notifier );
        var title = daemon.Controller.UiText.Activity.Name( slot );
        var operation = daemon.Controller.State.Operations.Admit( slot, daemon.Controller.UiText.Operations );

        daemon.Handle( new ServiceCompleted( operation.Id, Completed( slot ) ) );
        daemon.DrainUntil( ( ) => notifier.Tool.Calls( ).Length > 0 );

        var call = Assert.Single( notifier.Tool.Calls( ) );
        Assert.Contains( title, call, StringComparison.Ordinal );
        Assert.Contains( slot == OperationSlot.TextRecognition ? "Copied 4 characters" : Result, call, StringComparison.Ordinal );
    }

    [Fact]
    public async Task AFailedNotificationIsLoggedOnceAndItsResultWaitsForTheNextShowing( )
    {
        await using var notifier = new RecordedTool( 2, RecordCall + "exit 1\n" );
        using var daemon = Daemon( notifier );

        FinishRecording( daemon );
        FinishRecording( daemon );

        var warnings = File.ReadAllLines( LogPath ).Where( line => line.Contains( "desktop notification", StringComparison.Ordinal ) );
        Assert.Contains( "exit code 1", Assert.Single( warnings ), StringComparison.Ordinal );
        Assert.DoesNotContain( Result, File.ReadAllText( LogPath ), StringComparison.Ordinal );

        daemon.ShowThroughApplication( );
        daemon.PumpUntilShown( );
        daemon.PumpUntil( ( ) => daemon.Overlay!.HasActivated );
        daemon.AfterOwnerStep( );

        Assert.Contains( Result, daemon.Controller.State.Notices.Text, StringComparison.Ordinal );
        Assert.Contains( "Save recording", daemon.Controller.State.Notices.Text, StringComparison.Ordinal );
    }

    private DaemonControlTests.Daemon Daemon( RecordedTool notifier ) => new( launch: ["--daemon", "--log-file", LogPath], language: "en",
        tools: TestDesktopTools.Create( ) with { Notifier = notifier.Tool.Path } );

    private static OperationCompletion Completed( OperationSlot slot )
    {
        if ( slot == OperationSlot.TextRecognition )
        {
            return OperationCompletion.Of( new TextRecognized( 4, false ) );
        }

        return OperationCompletion.Of( new OperationMessage( Result ) );
    }

    /// <summary>A recording's save ends, and the owner takes the end of its notification's helper.</summary>
    private static void FinishRecording( DaemonControlTests.Daemon daemon )
    {
        var operation = daemon.Controller.State.Operations.Admit( OperationSlot.RecordingFinish, daemon.Controller.UiText.Operations );
        daemon.Handle( new ServiceCompleted( operation.Id, Completed( OperationSlot.RecordingFinish ) ) );
        daemon.DrainUntil<DesktopNotificationFinished>( _ => true );
    }

    public void Dispose( ) => _logs.Delete( true );
}
