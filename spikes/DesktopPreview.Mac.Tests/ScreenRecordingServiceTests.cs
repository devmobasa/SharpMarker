using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Interaction;
using SharpMarker.Platform.Mac;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class ScreenRecordingServiceTests
{
    [Fact]
    public async Task StartWaitsForTheFirstAcceptedFrameAndIncludesInk( )
    {
        using var files = PreviewTemporaryDirectory.ForExports( );
        var native = new RecordingTestBackend { HoldFirstFrame = true };
        var recorder = new PreviewScreenRecording( files.Root, native, files.Root );
        var starting = Start( recorder, stop: TestContext.Current.CancellationToken );
        await native.Started.Task;
        Assert.False( starting.IsCompleted );
        Assert.True( native.Target!.IncludeApplication );
        Assert.Equal( 0, native.Permissions );

        native.Stream.FirstFrame.SetResult( );
        using var result = await starting;
        Assert.True( result.TryGetValue( out _ ), result.Describe( UiText.English ) );
        await recorder.AbandonAsync( );
        Assert.Equal( 1, native.Stream.Stops );
        Assert.Empty( Directory.GetDirectories( files.Root ) );
        await recorder.ShutdownAsync( );
    }

    [AvaloniaFact]
    public async Task DenialNeverChoosesOrCreatesATake( )
    {
        using var files = PreviewTemporaryDirectory.ForExports( );
        var native = new RecordingTestBackend { Granted = false };
        using var session = ScreenRecordingLifetimeTests.Session( files, native );
        session.RecordingDisplayRequested = ( _, _ ) => throw new InvalidOperationException( );
        ScreenRecordingLifetimeTests.Begin( session );
        await session.RecordingWork;
        Assert.True( session.CapturePermissionDenied );
        Assert.Null( native.Target );
        Assert.Empty( Directory.GetFiles( files.Root ) );
        await session.ShutdownRecordingAsync( );
    }

    [Fact]
    public async Task CancelledChooserAndCancelledFirstFrameLeaveNoTake( )
    {
        using var files = PreviewTemporaryDirectory.ForExports( );
        var native = new RecordingTestBackend { HoldFirstFrame = true };
        var recorder = new PreviewScreenRecording( files.Root, native, files.Root );
        using var cancelled = await recorder.StartAsync( false, ( _, _ ) => Task.FromResult<PreviewCaptureTarget?>( null ), ( ) => { },
            CancellationToken.None );
        Assert.NotNull( cancelled.Failure );
        Assert.Null( native.Target );

        using var stop = new CancellationTokenSource( );
        var start = Start( recorder, stop: stop.Token );
        await native.Started.Task;
        stop.Cancel( );
        await Assert.ThrowsAnyAsync<OperationCanceledException>( ( ) => start );
        Assert.Equal( 1, native.Stream.Stops );
        Assert.Empty( Directory.GetDirectories( files.Root ) );
        await recorder.ShutdownAsync( );
    }

    [Fact]
    public async Task StopPublishesCollisionSafeMp4OnlyAfterRemuxAndRetiresTake( )
    {
        using var files = PreviewTemporaryDirectory.ForExports( );
        var native = new RecordingTestBackend( );
        var recorder = new PreviewScreenRecording( files.File( "takes" ), native, files.Root );
        using var start = await Start( recorder, stop: TestContext.Current.CancellationToken );
        var capture = Capture( files );
        Directory.CreateDirectory( capture.ScreenshotDirectory );
        File.WriteAllText( Path.Combine( capture.ScreenshotDirectory, "Recording.mp4" ), "earlier" );

        using var result = await recorder.FinishAsync( false, capture, CancellationToken.None );
        Assert.True( result.TryGetValue( out var message ), result.Describe( UiText.English ) );
        Assert.Equal( "Recording_1.mp4", Path.GetFileName( message.SavedPath ) );
        Assert.Equal( "remuxed", File.ReadAllText( message.SavedPath! ) );
        Assert.Equal( "earlier", File.ReadAllText( Path.Combine( capture.ScreenshotDirectory, "Recording.mp4" ) ) );
        Assert.Equal( 1, native.Stream.Stops );
        Assert.False( await recorder.FindAsync( ) );
        await recorder.ShutdownAsync( );
    }

    [Fact]
    public async Task ShutdownRetainsTakeAndNewHostCanRecoverWithoutPermission( )
    {
        using var files = PreviewTemporaryDirectory.ForExports( );
        var root = files.File( "takes" );
        var native = new RecordingTestBackend( );
        var recorder = new PreviewScreenRecording( root, native, files.Root );
        using var start = await Start( recorder, stop: TestContext.Current.CancellationToken );
        Assert.False( await recorder.FindAsync( ) );
        await recorder.ShutdownAsync( );

        var nextNative = new RecordingTestBackend { Granted = false };
        var next = new PreviewScreenRecording( root, nextNative, files.Root );
        Assert.True( await next.FindAsync( ) );
        using var result = await next.FinishAsync( true, Capture( files ), CancellationToken.None );
        Assert.True( result.TryGetValue( out _ ), result.Describe( UiText.English ) );
        Assert.Equal( 0, nextNative.Permissions );
        Assert.False( await next.FindAsync( ) );
        await next.ShutdownAsync( );
    }

    [Fact]
    public async Task FailedRemuxAndFailedPublicationKeepRecoverableTakeAndDiscardOnlyTakes( )
    {
        using var files = PreviewTemporaryDirectory.ForExports( );
        var native = new RecordingTestBackend { FailRemux = true };
        var recorder = new PreviewScreenRecording( files.File( "takes" ), native, files.Root );
        using var start = await Start( recorder, stop: TestContext.Current.CancellationToken );
        using var failed = await recorder.FinishAsync( false, Capture( files ), CancellationToken.None );
        Assert.NotNull( failed.Failure );
        Assert.True( await recorder.FindAsync( ) );

        native.FailRemux = false;
        var blocked = files.File( "blocked" );
        File.WriteAllText( blocked, "file" );
        using var failedSave = await recorder.FinishAsync( true, Capture( files ) with { ScreenshotDirectory = blocked }, CancellationToken.None );
        Assert.NotNull( failedSave.Failure );
        Assert.True( await recorder.FindAsync( ) );

        var unrelated = files.File( "takes/unrelated" );
        Directory.CreateDirectory( unrelated );
        File.WriteAllText( Path.Combine( unrelated, "keep" ), "mine" );
        await recorder.DiscardAsync( );
        Assert.False( await recorder.FindAsync( ) );
        Assert.True( File.Exists( Path.Combine( unrelated, "keep" ) ) );
        await recorder.ShutdownAsync( );
    }

    [Fact]
    public async Task AFailedSaveTellsTheRecordingNoticeWithoutTheExceptionText( )
    {
        using var files = PreviewTemporaryDirectory.ForExports( );
        var native = new RecordingTestBackend { FailRemux = true };
        var recorder = new PreviewScreenRecording( files.File( "takes" ), native, files.Root );
        using var start = await Start( recorder, stop: TestContext.Current.CancellationToken );

        using var failed = await recorder.FinishAsync( false, Capture( files ), CancellationToken.None );

        Assert.Equal( "The recording could not be saved; retained takes can be recovered or discarded.", failed.Describe( UiText.English ) );
        await recorder.ShutdownAsync( );
    }

    [Fact]
    public async Task RememberedDisplayUsesStableIdentityAndTurningOffForgetsIt( )
    {
        using var files = PreviewTemporaryDirectory.ForExports( );
        var native = new RecordingTestBackend( );
        var recorder = new PreviewScreenRecording( files.Root, native, files.Root );
        using var first = await Start( recorder, remember: true, stop: TestContext.Current.CancellationToken );
        await recorder.AbandonAsync( );
        await recorder.ShutdownAsync( );

        var next = new PreviewScreenRecording( files.Root, native, files.Root );
        uint? remembered = null;
        using var second = await next.StartAsync( true, ( id, _ ) =>
        {
            remembered = id;

            return Task.FromResult<PreviewCaptureTarget?>( ScreenCaptureTests.PreviewTarget );
        }, ( ) => { }, CancellationToken.None );
        Assert.Equal( ScreenCaptureTests.Target.DisplayId, remembered );
        await next.AbandonAsync( );

        using var third = await next.StartAsync( false, ( id, _ ) =>
        {
            Assert.Null( id );

            return Task.FromResult<PreviewCaptureTarget?>( null );
        }, ( ) => { }, CancellationToken.None );
        Assert.False( File.Exists( files.File( "display" ) ) );
        await next.ShutdownAsync( );
    }

    [Fact]
    public async Task AnotherHostCannotRecoverOrDiscardAnActiveTake( )
    {
        using var files = PreviewTemporaryDirectory.ForExports( );
        var native = new RecordingTestBackend( );
        var first = new PreviewScreenRecording( files.Root, native, files.Root );
        using var start = await Start( first, stop: TestContext.Current.CancellationToken );
        var second = new PreviewScreenRecording( files.Root, native, files.Root );
        await Assert.ThrowsAsync<IOException>( ( ) => second.DiscardAsync( ) );
        await first.ShutdownAsync( );
        Assert.True( await second.FindAsync( ) );
        await second.DiscardAsync( );
        await second.ShutdownAsync( );
    }

    [Fact]
    public async Task RevocationDuringSelectionUsesThePermissionNoticeAndCleansTheStart( )
    {
        using var files = PreviewTemporaryDirectory.ForExports( );
        var native = new RecordingTestBackend { FailStart = true };
        var recorder = new PreviewScreenRecording( files.Root, native, files.Root );
        using var result = await Start( recorder, stop: TestContext.Current.CancellationToken );
        Assert.Equal( PreviewCaptureFailure.PermissionDenied, Assert.IsType<PreviewCaptureNotice>( result.Failure!.Feedback ).Reason );
        Assert.Empty( Directory.GetDirectories( files.Root ) );
        await recorder.ShutdownAsync( );
    }

    internal static Task<OperationCompletion<RecordingBegun>> Start( PreviewScreenRecording recorder, bool remember = false, CancellationToken stop = default )
    {
        return recorder.StartAsync( remember, ( _, _ ) => Task.FromResult<PreviewCaptureTarget?>( ScreenCaptureTests.PreviewTarget ), ( ) => { }, stop );
    }

    internal static CaptureConfig Capture( PreviewTemporaryDirectory files ) => new( )
    {
        ScreenshotDirectory = files.File( "saved" ),
        PdfFilenameTemplate = "{page}"
    };
}

internal sealed class RecordingTestBackend : IMacRecordingBackend
{
    internal bool Granted { get; set; } = true;

    internal int Permissions { get; private set; }

    internal bool HoldFirstFrame { get; init; }

    internal bool FailRemux { get; set; }

    internal bool FailStart { get; init; }

    internal MacCaptureTarget? Target { get; private set; }

    internal RecordingTestStream Stream { get; private set; } = new( );

    internal Action? Ended { get; private set; }

    internal TaskCompletionSource Started { get; } = new( TaskCreationOptions.RunContinuationsAsynchronously );

    public bool RequestAccessExplicit( )
    {
        Permissions++;

        return Granted;
    }

    public string DisplayKey( uint display ) => "stable-display";

    public uint ResolveDisplay( string key ) => ScreenCaptureTests.Target.DisplayId;

    public Task<IMacRecordingStream> StartAsync( MacCaptureTarget target, string path, Action ended, CancellationToken stop )
    {
        if ( FailStart )
        {
            throw new MacRecordingException( MacCaptureFailure.PermissionDenied, "Access was revoked during selection." );
        }

        Target = target;
        Ended = ended;
        File.WriteAllText( path, "fragmented" );
        Stream = new( );
        if ( !HoldFirstFrame )
        {
            Stream.FirstFrame.SetResult( );
        }

        Started.TrySetResult( );

        return Task.FromResult<IMacRecordingStream>( Stream );
    }

    public Task RemuxAsync( string source, string destination, IMacRecordingFiles files, CancellationToken stop )
    {
        stop.ThrowIfCancellationRequested( );
        if ( FailRemux )
        {
            throw new IOException( "invalid fragments" );
        }

        File.WriteAllText( destination, "remuxed" );

        return Task.CompletedTask;
    }
}

internal sealed class RecordingTestStream : IMacRecordingStream
{
    internal TaskCompletionSource? StopWait { get; set; }

    internal TaskCompletionSource StopStarted { get; } = new( TaskCreationOptions.RunContinuationsAsynchronously );

    internal TaskCompletionSource FirstFrame { get; } = new( TaskCreationOptions.RunContinuationsAsynchronously );

    public Task Ready => FirstFrame.Task;

    internal int Stops { get; private set; }

    public Task StopAsync( )
    {
        Stops++;
        StopStarted.TrySetResult( );

        return StopWait?.Task ?? Task.CompletedTask;
    }
}
