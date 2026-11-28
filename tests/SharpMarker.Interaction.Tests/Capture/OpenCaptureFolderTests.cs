using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class OpenCaptureFolderTests
{
    [Theory]
    [InlineData( true, "Capture folder opened" )]
    [InlineData( false, "Could not open capture folder" )]
    public void TheDefaultKeyRequestsTheConfiguredFolderAndCompletionShowsANotice( bool success, string notice )
    {
        var config = new AppConfig { Capture = new( ) { ScreenshotDirectory = "~/Pictures/My captures" } };
        var s = Scenario
            .Start( config )
            .Key( "Ctrl+Alt+O" );
        var request = Assert.Single( s.Effects.OfType<OpenCaptureDirectory>( ) );
        Assert.Equal( "~/Pictures/My captures", request.Directory );

        s.Command( CommandNames.OpenCaptureFolder );

        Assert.Single( s.Effects.OfType<OpenCaptureDirectory>( ) );
        Assert.Equal( "Finish the current operation first", s.App.State.Notices.Text );
        OperationCompletion<OperationMessage> completion = success ? new OperationMessage( notice ) : new OperationFailure( notice );
        s.Complete( request, completion );

        Assert.Equal( notice, s.App.State.Notices.Text );
        Assert.False( s.App.State.Operations.IsBusy( OperationSlot.CaptureFolder ) );
    }
}
