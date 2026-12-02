using SharpMarker.Platform.Mac;

namespace SharpMarker.DesktopPreview.Tests;

/// <summary>
/// The display a target was chosen on travels through the preview's own target type: the smoke check's freeze and recording, which
/// pass their target through shared code, still give the Mac backend the display geometry it checks before it captures.
/// </summary>
public sealed class CaptureTargetConversionTests
{
    /// <summary>Every field differs from the target's own, so a conversion that fills one from the target shows.</summary>
    private static readonly MacCaptureDisplay Selected = new( 9, new( 10, 20, 8, 6 ), 16, 12, 90 );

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
    public void ADesktopSnapshotKeepsEveryDisplayAndWindowInOrder( )
    {
        var other = new MacCaptureDisplay( 3, new( -1440, 0, 1440, 900 ), 2880, 1800 );
        var front = new MacCaptureWindow( 41, 4242, 0, 0.5, new( -100, 20, 300, 200 ) );
        var back = new MacCaptureWindow( 42, 4243, 3, 1, new( 10, 30, 640, 480 ) );
        var desktop = new MacDesktopSnapshot( [Selected, other], [front, back], 4242 );

        var converted = desktop.ToPreview( );

        Assert.Equal( [Selected, other], converted.Displays.Select( display => display.ToMac( ) ) );
        Assert.Equal( [new( 41, 4242, 0, 0.5, new( -100, 20, 300, 200 ) ), new PreviewCaptureWindow( 42, 4243, 3, 1, new( 10, 30, 640, 480 ) )],
            converted.Windows );
        Assert.Equal( 4242, converted.FrontmostProcessId );
    }

    [Fact]
    public void AnUninitializedWindowListStaysUninitialized( )
    {
        var desktop = new MacDesktopSnapshot( [Selected], default, 4242 );

        var converted = desktop.ToPreview( );

        Assert.Equal( [Selected], converted.Displays.Select( display => display.ToMac( ) ) );
        Assert.True( converted.Windows.IsDefault );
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

        try
        {
            using var started = await recorder.StartAsync( false, ( _, _ ) => Task.FromResult<PreviewCaptureTarget?>( Chosen.ToPreview( ) ), ( ) => { },
                TestContext.Current.CancellationToken );

            await recorder.AbandonAsync( );
        }
        finally
        {
            await recorder.ShutdownAsync( );
        }

        Assert.Equal( Selected, native.Target!.ExpectedDisplay );
    }
}
