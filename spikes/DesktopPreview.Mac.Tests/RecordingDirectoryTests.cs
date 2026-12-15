using SharpMarker.Interaction;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class RecordingDirectoryTests
{
    [Theory]
    [InlineData( false, false )]
    [InlineData( true, false )]
    [InlineData( false, true )]
    [InlineData( true, true )]
    public async Task StopAndRecoveryUseTheSameMacCaptureDirectoryResolution( bool recover, bool homeRelative )
    {
        using var files = PreviewTemporaryDirectory.ForExports( );

        // Even the old resolver must only write inside the explicit temporary root during the red regression.
        var configured = "/home/.." + files.File( "unresolved" );
        if ( homeRelative )
        {
            configured = "~/recorded";
        }

        var native = new RecordingTestBackend( );
        var recorder = new PreviewScreenRecording( files.File( "takes" ), native, files.Root );
        try
        {
            using var start = await ScreenRecordingServiceTests.Start( recorder, stop: TestContext.Current.CancellationToken );
            if ( recover )
            {
                await recorder.ShutdownAsync( );
                recorder = new( files.File( "takes" ), native, files.Root );
            }

            var config = ScreenRecordingServiceTests.Capture( files ) with { ScreenshotDirectory = configured };
            using var result = await recorder.FinishAsync( recover, config, TestContext.Current.CancellationToken );
            Assert.True( result.TryGetValue( out var message ), result.Describe( UiText.English ) );

            var expected = PreviewExportService.ResolveDirectory( configured, files.Root );
            Assert.Equal( Path.Combine( expected, "Recording.mp4" ), message.SavedPath );
            Assert.Equal( "remuxed", File.ReadAllText( message.SavedPath! ) );
            Assert.False( await recorder.FindAsync( ) );
        }
        finally
        {
            await recorder.ShutdownAsync( );
        }
    }
}
