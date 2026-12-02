using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Interaction;
using SharpMarker.Platform.Mac;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class ScreenCaptureLifetimeTests
{
    [AvaloniaFact]
    public async Task DisplayReadReplacementCannotUseTheReplacementControllersOperation( )
    {
        using var files = new ExportTestDirectory( );
        var backend = new FakeMacCaptureBackend( );
        using var session = ScreenCaptureTests.Session( backend, files );
        session.CaptureTargetRequested = ( ) =>
        {
            session.Restore( session.Snapshot );
            session.Controller.State.Operations.Admit( OperationSlot.Capture, UiText.English.Operations );

            return ScreenCaptureTests.PreviewTarget;
        };
        session.Execute( CommandNames.CaptureFileFull );
        await session.CaptureWork;

        Assert.True( session.Controller.State.Operations.IsBusy( OperationSlot.Capture ) );
        Assert.Empty( Directory.GetFiles( files.Path ) );
        Assert.Equal( 0, backend.Captures );
    }

    [AvaloniaFact]
    public async Task DisplayReadFailureIsReportedAndReleasesBusyState( )
    {
        using var files = new ExportTestDirectory( );
        var backend = new FakeMacCaptureBackend( );
        using var session = ScreenCaptureTests.Session( backend, files );
        session.CaptureTargetRequested = ( ) => throw new InvalidOperationException( "Display enumeration failed" );
        session.Execute( CommandNames.CaptureFileFull );
        await session.CaptureWork;

        Assert.False( session.Controller.State.Operations.IsBusy( OperationSlot.Capture ) );
        Assert.Contains( "display", session.Notice, StringComparison.OrdinalIgnoreCase );
        Assert.Equal( 0, backend.Captures );
    }

    [AvaloniaFact]
    public async Task HiddenCaptureDeadlineRejectsLatePixelsAndRetiresItsTimer( )
    {
        using var files = new ExportTestDirectory( );
        var time = new ReadinessTestTime( );
        var backend = new FakeMacCaptureBackend { Pending = new( TaskCreationOptions.RunContinuationsAsynchronously ) };
        using var session = ScreenCaptureTests.Session( backend, files, time: time );
        session.Execute( CommandNames.CaptureFullScreen );
        var work = session.CaptureWork;
        time.Advance( ExpiredCaptureMilliseconds );
        EditingTestHost.Pump( );
        backend.Pending.SetResult( FakeMacCaptureBackend.Pixels( ) );
        await work;

        Assert.Empty( Directory.GetFiles( files.Path ) );
        Assert.False( session.Controller.State.Operations.IsBusy( OperationSlot.Capture ) );
        Assert.Equal( 0, time.ActiveTimers );
    }

    [Fact]
    public async Task CancellationBeforeExplicitCaptureHasNoPermissionOrDeliverySideEffects( )
    {
        using var files = new ExportTestDirectory( );
        var backend = new FakeMacCaptureBackend { Granted = false };
        var clipboard = new ExportTestClipboard( );
        var service = new PreviewScreenCapture( new( backend ), clipboard );
        using var stop = new CancellationTokenSource( );
        stop.Cancel( );

        await Assert.ThrowsAnyAsync<OperationCanceledException>( ( ) =>
            service.RunAsync( ScreenCaptureTests.PreviewTarget, "both", files.Config, new( "Page" ), stop.Token ) );
        Assert.Equal( 0, backend.Requests );
        Assert.Equal( 0, backend.Captures );
        Assert.Empty( Directory.GetFiles( files.Path ) );
        Assert.Null( clipboard.Bytes );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task CaptureBothKeepsTheSuccessfulSinkWhenTheOtherFails( bool failClipboard )
    {
        using var files = new ExportTestDirectory( );
        var clipboard = new ExportTestClipboard { Fail = failClipboard };
        var config = files.Config;
        if ( !failClipboard )
        {
            var blocked = Path.Combine( files.Path, "blocked" );
            File.WriteAllText( blocked, "file" );
            config = config with { ScreenshotDirectory = Path.Combine( blocked, "child" ) };
        }

        var service = new PreviewScreenCapture( new( new FakeMacCaptureBackend( ) ), clipboard );
        using var result = await service.RunAsync( ScreenCaptureTests.PreviewTarget, "both", config, new( "Page", "Board", "Page" ), CancellationToken.None );
        Assert.NotNull( result.Failure );
        Assert.Equal( !failClipboard, clipboard.Bytes is not null );
        Assert.Equal( failClipboard, File.Exists( Path.Combine( files.Path, "Page.png" ) ) );
    }

    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task HideOrEscapeCancelsPendingCaptureWithoutLateDelivery( bool escape )
    {
        using var files = new ExportTestDirectory( );
        var backend = new FakeMacCaptureBackend { Pending = new( TaskCreationOptions.RunContinuationsAsynchronously ) };
        using var session = ScreenCaptureTests.Session( backend, files );
        session.Execute( CommandNames.CaptureFullScreen );
        var work = session.CaptureWork;
        if ( escape )
        {
            session.Handle( new KeyEvent( session.Now, KeyCode.Escape, "", true, false, Modifiers.None ) );
        }
        else
        {
            session.Suspend( );
        }

        backend.Pending.SetResult( FakeMacCaptureBackend.Pixels( ) );
        await work;
        Assert.Empty( Directory.GetFiles( files.Path ) );
        Assert.False( session.Controller.State.Operations.IsBusy( OperationSlot.Capture ) );
    }

    [AvaloniaFact]
    public async Task ExplicitRetryClearsDenialAndRetainsTheRequestedSink( )
    {
        using var files = new ExportTestDirectory( );
        var backend = new FakeMacCaptureBackend { Granted = false };
        using var session = ScreenCaptureTests.Session( backend, files );
        session.Execute( CommandNames.CaptureFileFull );
        await session.CaptureWork;
        Assert.True( session.CapturePermissionDenied );

        backend.Granted = true;
        session.RetryScreenCapture( );
        await session.CaptureWork;
        Assert.False( session.CapturePermissionDenied );
        Assert.Single( Directory.GetFiles( files.Path ) );
        Assert.Equal( 1, backend.Requests );
        Assert.Equal( 1, backend.Captures );
    }

    private const int ExpiredCaptureMilliseconds = 31000;
}
