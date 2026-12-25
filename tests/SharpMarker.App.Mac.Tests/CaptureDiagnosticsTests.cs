using Avalonia.Headless.XUnit;
using SharpMarker.Config;

namespace SharpMarker.App.Mac.Tests;

public sealed class CaptureDiagnosticsTests
{
    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task DebugInfoReportsPassivePermissionAndRecordingStateWithoutPaths( bool granted )
    {
        using var files = new PreviewTemporaryDirectory( );

        // capture
        var backend = new FakeMacCaptureBackend { Granted = granted };
        var capture = new PreviewScreenCapture( new( backend ), new ExportTestClipboard( ) );

        // session
        using var session = new PreviewSession( new PreviewSessionServices
        {
            Time = new ReadinessTestTime( ),
            ScreenCapture = capture,
            ScreenRecording = new PreviewScreenRecording( files.File( "takes" ), new RecordingTestBackend( ), files.Root )
        } )
        {
            RecordingDisplayRequested = ( _, _ ) => Task.FromResult<PreviewCaptureTarget?>( ScreenCaptureTests.PreviewTarget )
        };

        var config = PreviewProfile.DefaultConfig with { Capture = ScreenRecordingServiceTests.Capture( files ) };
        session.ApplyPreferences( PreviewPreferences.Defaults with { Authored = config } );

        // clipboard
        var report = "";
        session.DebugTextRequested = ( text, _ ) =>
        {
            report = text;

            return Task.CompletedTask;
        };

        session.Execute( CommandNames.CopyDebugInfo );
        await session.DebugInfoWork;
        Assert.Contains( "Desktop acquisition: available", report, StringComparison.Ordinal );
        Assert.Contains( granted ? "Screen Recording permission: granted" : "Screen Recording permission: not granted", report, StringComparison.Ordinal );
        Assert.Contains( "Screen recording: idle", report, StringComparison.Ordinal );

        ScreenRecordingLifetimeTests.Begin( session );
        await session.RecordingWork;
        backend.Granted = !granted;
        session.Execute( CommandNames.CopyDebugInfo );
        await session.DebugInfoWork;
        Assert.Contains( "Screen recording: active", report, StringComparison.Ordinal );
        Assert.Contains( granted ? "Screen Recording permission: not granted" : "Screen Recording permission: granted", report, StringComparison.Ordinal );
        Assert.DoesNotContain( "capture stages pending", report, StringComparison.Ordinal );
        Assert.DoesNotContain( files.Root, report, StringComparison.Ordinal );
        Assert.Equal( 0, backend.Requests );
        Assert.Equal( 0, backend.Captures );
        await session.ShutdownRecordingAsync( );
    }

    [Fact]
    public async Task UncomposedSessionReportsUnavailableCaptureAndUnknownPermission( )
    {
        using var session = new PreviewSession( );
        var report = "";
        session.DebugTextRequested = ( text, _ ) =>
        {
            report = text;

            return Task.CompletedTask;
        };

        session.Execute( CommandNames.CopyDebugInfo );
        await session.DebugInfoWork;
        Assert.Contains( "Desktop acquisition: unavailable", report, StringComparison.Ordinal );
        Assert.Contains( "Screen Recording permission: unknown", report, StringComparison.Ordinal );
        Assert.Contains( "Screen recording: idle", report, StringComparison.Ordinal );
        Assert.DoesNotContain( "capture stages pending", report, StringComparison.Ordinal );
    }
}
