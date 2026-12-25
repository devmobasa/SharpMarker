using Avalonia.Headless.XUnit;
using SharpMarker.Domain;
using SharpMarker.Interaction;
using SharpMarker.Platform.Mac;
using SharpMarker.Services.Capture;

namespace SharpMarker.App.Mac.Tests;

/// <summary>Prepared captures retain typed permission notices and only current work updates permission feedback.</summary>
public sealed class CanvasPreparationPermissionTests
{
    [Fact]
    public async Task PreparationRetainsTheExactTypedDirectCaptureNotice( )
    {
        var notice = new PreviewCaptureNotice( PreviewCaptureFailure.PermissionDenied );
        var desktop = new RefusedDesktop( notice );
        var prepared = await new ExportPreparationService( desktop ).PrepareAsync( Scene.Create( "Live" ), Backdrop.Live,
            new( new( 8, 6 ) ), new( 8, 6, 1, null, null ), new Dictionary<AssetId, AssetInfo>( ), _ => null, true,
            TestContext.Current.CancellationToken );

        var failure = Assert.IsType<ExportPreparationFailure>( prepared.Value );
        Assert.Null( failure.Refusal );
        Assert.Same( notice, failure.Notice );
    }

    [AvaloniaFact]
    public async Task FreshPreparedSuccessClearsAnEarlierPermissionDenialBeforeDelivery( )
    {
        using var files = new ExportTestDirectory( );
        var backend = new FakeMacCaptureBackend { Granted = false };
        using var session = CreateSession( files, backend );
        await session.RunCanvasEffect( Request( session ) );
        Assert.True( session.CapturePermissionDenied );
        Assert.NotEmpty( session.Notice );
        Assert.Empty( Directory.GetFiles( files.Path ) );

        backend.Granted = true;
        var reported = new List<string>( );
        session.HostNoticeChanged += reported.Add;
        await session.RunCanvasEffect( Request( session ) );

        Assert.False( session.CapturePermissionDenied );
        Assert.Contains( "", reported );
        Assert.Equal( 1, backend.Captures );
        Assert.Single( Directory.GetFiles( files.Path ) );
    }

    [AvaloniaFact]
    public async Task ReplacedPreparationCannotReportItsLatePermissionFailureIntoTheSuccessor( )
    {
        using var files = new ExportTestDirectory( );
        var pending = new TaskCompletionSource<MacCaptureResult>( TaskCreationOptions.RunContinuationsAsynchronously );
        var entered = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        var backend = new FakeMacCaptureBackend { Pending = pending, Capturing = ( ) => entered.TrySetResult( ) };
        using var session = CreateSession( files, backend );
        var work = session.RunCanvasEffect( Request( session ) );
        await entered.Task.WaitAsync( TimeSpan.FromSeconds( 5 ), TestContext.Current.CancellationToken );
        session.Restore( session.Snapshot );
        var successor = session.Controller.State.Operations.Admit( OperationSlot.Export, UiText.English.Operations );
        var reported = new List<string>( );
        session.HostNoticeChanged += reported.Add;
        pending.SetResult( new( Failure: MacCaptureFailure.PermissionDenied ) );
        await work;

        Assert.True( session.Controller.State.Operations.IsBusy( OperationSlot.Export ) );
        Assert.True( successor.Accepted );
        Assert.False( session.CapturePermissionDenied );
        Assert.Empty( reported );
        Assert.Empty( Directory.GetFiles( files.Path ) );
    }

    private static PreviewSession CreateSession( ExportTestDirectory files, FakeMacCaptureBackend backend )
    {
        var clipboard = new ExportTestClipboard( );
        var launcher = new PreviewLauncher( ( _, _ ) => Task.CompletedTask );
        var session = new PreviewSession( new PreviewSessionServices
        {
            Time = new ReadinessTestTime( ),
            ImageClipboard = clipboard,
            Launcher = launcher,
            ScreenCapture = new PreviewScreenCapture( new( backend ), clipboard )
        } );
        session.CaptureTargetRequested = ( ) => ScreenCaptureTests.PreviewTarget;
        session.ApplyPreferences( session.Preferences with { Authored = session.Preferences.Authored with { Capture = files.Config } } );
        session.Resize( new( 8, 6 ), 1 );
        Assert.True( session.Snapshot.Document.BackdropOf( session.Snapshot.Document.Active ).IsLive );

        return session;
    }

    private static ExportCanvas Request( PreviewSession session )
    {
        var admitted = session.Controller.State.Operations.Admit( OperationSlot.Export, UiText.English.Operations );
        Assert.True( admitted.Accepted );

        return new( admitted.Id, session.Snapshot, session.Snapshot.Document.ActiveScene, true, false );
    }

    private sealed class RefusedDesktop( WorkerNotice notice ) : IDesktopCapture
    {
        public bool Available => true;

        public Task<DirectCaptureResult> CaptureAsync( TimeSpan budget, CancellationToken stop, string? output = null ) =>
            Task.FromResult( new DirectCaptureResult( null, false, notice ) );
    }
}
