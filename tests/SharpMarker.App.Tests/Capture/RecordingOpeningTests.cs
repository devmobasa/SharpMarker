using SharpMarker.Config;
using SharpMarker.Interaction.Chrome;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Operations;

namespace SharpMarker.App.Tests;

[Collection( "Native overlay" )]
public sealed class RecordingOpeningTests
{
    [Fact]
    public void UntilChangedReopensOnTheNextOpeningWhenTheTakeChanged( )
    {
        string video = "";
        using var daemon = new DaemonControlTests.Daemon( prepare: ( paths, store ) =>
        {
            var folder = Directory.CreateDirectory( Path.Combine( paths.StateDirectory, PathNames.Recordings, "one" ) ).FullName;
            video = Path.Combine( folder, "take.mkv" );
            File.WriteAllText( video, "video" );

            var config = store.Load( ).Config;
            Assert.True( store.Save( config with { Overlay = config.Overlay with { DecisionLater = DecisionLater.UntilChanged } } ).Success );
        } );
        daemon.DrainUntil( ( ) => daemon.Controller.State.UnfinishedRecording );
        var original = daemon.Controller.RecordingCondition;
        daemon.ShowThroughApplication( );
        daemon.PumpUntilShown( );

        daemon.Controller.Execute( CommandNames.ShowWaitingMessages );
        daemon.Controller.Handle( new KeyEvent( TimeProvider.System.GetTimestamp( ), KeyCode.Escape, "", true, false, Modifiers.None ) );
        Assert.DoesNotContain( daemon.Controller.Build( ), node => node.Key.Owner == "recoveries" );

        daemon.Hide( );
        File.AppendAllText( video, " changed" );
        daemon.ShowThroughApplication( );
        daemon.PumpUntilShown( );
        daemon.DrainUntil( ( ) => daemon.Controller.RecordingCondition != original );

        Assert.Contains( daemon.Controller.Build( ), node => node.Payload is WidgetVisual { Label: "Recover" } );
    }

    [Fact]
    public void ARealFailedRecoverySaveReoffersTheSameConditionThroughCaptureCoordinator( )
    {
        string video = "";
        using var daemon = new DaemonControlTests.Daemon( prepare: ( paths, store ) =>
        {
            var folder = Directory.CreateDirectory( Path.Combine( paths.StateDirectory, PathNames.Recordings, "one" ) ).FullName;
            video = Path.Combine( folder, "take.mkv" );
            File.WriteAllText( video, "video" );

            var blocked = Path.Combine( paths.StateDirectory, "blocked" );
            File.WriteAllText( blocked, "not a directory" );

            var config = store.Load( ).Config;
            Assert.True( store.Save( config with { Capture = config.Capture with { ScreenshotDirectory = blocked } } ).Success );
        } );
        daemon.DrainUntil( ( ) => daemon.Controller.State.UnfinishedRecording );
        var original = daemon.Controller.RecordingCondition;
        var request = Assert.Single( daemon.Controller.Execute( CommandNames.RecoverRecording ).Effects.OfType<FinishScreenRecording>( ) );
        Assert.False( daemon.Controller.State.UnfinishedRecording );

        daemon.Dispatch( request );
        daemon.DrainUntil( ( ) => !daemon.Controller.State.Operations.IsBusy( OperationSlot.RecordingFinish ) &&
            daemon.Controller.State.UnfinishedRecording );

        Assert.True( daemon.Controller.State.UnfinishedRecording );
        Assert.Equal( original, daemon.Controller.RecordingCondition );
        Assert.True( File.Exists( video ) );
        Assert.Contains( daemon.Controller.Build( ), node => node.Payload is WidgetVisual { Label: "Recover" } );
    }
}
