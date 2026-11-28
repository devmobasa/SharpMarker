using System.Runtime.Versioning;
using SharpMarker.App;
using SharpMarker.Config;
using SharpMarker.Services;
using SharpMarker.Services.Diagnostics;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

public sealed partial class DaemonControlTests
{
    [Fact]
    [SupportedOSPlatform( "linux" )]
    public void HiddenLongJobCompletionNotifiesOnceAndLeavesAnUnreadHistoryEntry( )
    {
        using var notifier = new StandInTool( "printf '%s\\n' \"$*\" >> \"$0.calls\"\n" );
        using var daemon = new Daemon( tools: TestDesktopTools.Create( ) with { Notifier = notifier.Path } );
        var operation = daemon.Controller.State.Operations.Admit( OperationSlot.TextRecognition, daemon.Controller.UiText.Operations );
        daemon.Handle( new ServiceCompleted( operation.Id, OperationCompletion.Of( new TextRecognized( 4, false ) ) ) );
        daemon.DrainUntil( ( ) => notifier.Calls( ).Length > 0 );
        Assert.Contains( "Copied 4 characters", File.ReadAllText( notifier.Path + ".calls" ), StringComparison.Ordinal );
        Assert.Equal( 1, daemon.Controller.State.Operations.History.UnreadCount );
        daemon.Handle( new ServiceCompleted( operation.Id, OperationCompletion.Of( new TextRecognized( 4, false ) ) ) );
        Assert.Single( File.ReadAllLines( notifier.Path + ".calls" ) );
    }

    [Fact]
    public async Task SocketAndTrayReceiptsShowTheirRealRefusalsAndClearDoesNotRunAnOverlayCommand( )
    {
        using var daemon = new Daemon( );
        daemon.Handle( new ActivationRequested( new( DaemonControl.ExecuteCommand, 0, "not_a_command" ), Rejected: true ) );
        daemon.Handle( new TrayRequested( new( CommandNames.CopyShapes ) ) );
        var read = new CommandHistoryRequest( false );
        daemon.Handle( new CommandHistoryAsked( read ) );
        var answer = await read.Answer;
        Assert.NotNull( answer.Performance );
        Assert.NotEmpty( answer.Performance.Buckets );
        Assert.All( answer.Performance.Buckets, bucket => Assert.Equal( 0, bucket.Frames ) );
        Assert.Equal( 2, answer.Entries.Length );
        Assert.Equal( ReceivedCommandSource.Tray, answer.Entries[0].Source );
        Assert.NotNull( answer.Entries[0].Refusal );
        Assert.Equal( ReceivedCommandSource.ActivationSocket, answer.Entries[1].Source );
        Assert.Contains( "unknown", answer.Entries[1].Refusal, StringComparison.OrdinalIgnoreCase );
        var clear = new CommandHistoryRequest( true );
        daemon.Handle( new CommandHistoryAsked( clear ) );
        Assert.Empty( (await clear.Answer).Entries );
        Assert.Null( daemon.Overlay );
    }
}
