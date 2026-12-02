using SharpMarker.Platform.Mac;

namespace SharpMarker.DesktopPreview.Tests;

/// <summary>
/// The display a target was chosen on travels through the preview's own target type: the smoke check's freeze and recording, which
/// pass their target through shared code, still give the Mac backend the display geometry it checks before it captures.
/// </summary>
public sealed class CaptureTargetConversionTests
{
    private static readonly MacCaptureDisplay Selected = new( 7, new( 10, 20, 8, 6 ), 8, 6, 90 );

    private static readonly MacCaptureTarget Chosen = ScreenCaptureTests.Target with { ExpectedDisplay = Selected, IncludeApplication = true };

    [Fact]
    public void AChosenTargetKeepsItsExpectedDisplayThroughThePreviewsTarget( )
    {
        var returned = Chosen
            .ToPreview( )
            .ToMac( );

        Assert.Equal( Chosen, returned );
    }

    [Fact]
    public async Task ABackgroundCaptureGivesTheBackendTheExpectedDisplay( )
    {
        var backend = new FakeMacCaptureBackend( );
        var service = new PreviewScreenCapture( new( backend ), new ExportTestClipboard( ) );

        await service.CaptureBackgroundAsync( Chosen.ToPreview( ), TestContext.Current.CancellationToken );

        Assert.Equal( Selected, backend.Target!.ExpectedDisplay );
    }

    [Fact]
    public async Task ARecordingGivesTheBackendTheExpectedDisplay( )
    {
        using var files = new PreviewTemporaryDirectory( );
        var native = new RecordingTestBackend( );
        var recorder = new PreviewScreenRecording( files.Root, native, files.Root );

        using var started = await recorder.StartAsync( false, ( _, _ ) => Task.FromResult<PreviewCaptureTarget?>( Chosen.ToPreview( ) ), ( ) => { },
            TestContext.Current.CancellationToken );

        await recorder.AbandonAsync( );
        Assert.Equal( Selected, native.Target!.ExpectedDisplay );
    }
}
