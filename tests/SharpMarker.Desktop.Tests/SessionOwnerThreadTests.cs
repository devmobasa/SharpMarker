using System.Collections.Immutable;
using Avalonia.Headless.XUnit;
using Avalonia.Platform;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction;
using SharpMarker.Interaction.Operations;
using SharpMarker.Services.Capture;

namespace SharpMarker.Desktop.Tests;

public sealed class SessionOwnerThreadTests
{
    private const string OwnerMessage = "Preview state belongs to its creating UI thread.";

    private static readonly Dictionary<string, Func<PreviewSession, ChangingPlatformSettings, Task>> Calls = BuildCalls( );

    public static TheoryData<string> EntryPoints => new( Calls.Keys );

    [AvaloniaTheory]
    [MemberData( nameof( EntryPoints ) )]
    public async Task OwnerCheckedEntryPointThrowsOffOwnerThread( string entryPoint )
    {
        var platform = new ChangingPlatformSettings( "en" );
        using var session = new PreviewSession( new PreviewSessionServices { PlatformSettings = platform, ReadEnvironment = _ => null } );

        var error = await Task.Run( ( ) => RecordOwnerExceptionAsync( session, platform, entryPoint ), TestContext.Current.CancellationToken );

        var invalid = Assert.IsType<InvalidOperationException>( error );
        Assert.Equal( OwnerMessage, invalid.Message );
    }

    [AvaloniaFact]
    public async Task ResolveCaptureAccessPostAwaitCheckOwnerReportsAndThrowsOffOwnerThread( )
    {
        // The post-await CheckOwner() sits inside ResolveCaptureAccessAsync's try/catch, which reports it
        // to Links.Failures as PreviewFailureNames.CapturePermission and treats permission as denied. Falling through
        // to OpenCaptureSettingsAsync() then throws synchronously from its own CheckOwner() into CapturePermissionWork.
        var activation = new TaskCompletionSource( TaskCreationOptions.None );
        var recorded = new TaskCompletionSource<(string Name, Exception? Error)>( TaskCreationOptions.RunContinuationsAsynchronously );
        using var session = new PreviewSession( new PreviewSessionServices { ScreenCapture = new DeniedCapture( ) } );
        session.Links.Failures.SendTo( ( name, error ) => recorded.TrySetResult( (name, error) ) );

        // Select a retry command that requires authorization before RetryScreenCapture enters ResolveCaptureAccessAsync.
        session.Execute( CommandNames.CaptureClipboardRegion );
        session.CaptureActivationRequested = ( ) => activation.Task;

        var previousContext = SynchronizationContext.Current;
        try
        {
            // Clear the context only while starting the async call so its internal await captures null.
            SynchronizationContext.SetSynchronizationContext( null );
            session.RetryScreenCapture( );
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext( previousContext );
        }

        await Task.Run( ( ) => activation.SetResult( ), TestContext.Current.CancellationToken );
        var thrown = await Assert.ThrowsAsync<InvalidOperationException>( ( ) => session.CapturePermissionWork
            .WaitAsync( TimeSpan.FromSeconds( WorkerTimeoutSeconds ), TestContext.Current.CancellationToken ) );
        var (failureName, failureError) = await recorded.Task.WaitAsync( TimeSpan.FromSeconds( WorkerTimeoutSeconds ), TestContext.Current.CancellationToken );

        Assert.Equal( OwnerMessage, thrown.Message );
        Assert.Equal( PreviewFailureNames.CapturePermission, failureName );
        var reported = Assert.IsType<InvalidOperationException>( failureError );
        Assert.Equal( OwnerMessage, reported.Message );
    }

    [AvaloniaFact]
    public async Task ResolveCaptureAccessEntryCheckOwnerThrowsWhenSampleContinuesOffOwnerThread( )
    {
        var frameReady = new TaskCompletionSource( TaskCreationOptions.None );
        var recorded = new TaskCompletionSource<Exception?>( TaskCreationOptions.RunContinuationsAsynchronously );
        using var session = new PreviewSession( new PreviewSessionServices { ScreenCapture = new DeniedCapture( ) } )
        {
            CaptureTargetRequested = ( ) => new( 1, 100, 100, 0 ),
            SampleFrameRequested = _ => frameReady.Task
        };
        session.Links.Failures.SendTo( ( _, error ) => recorded.TrySetResult( error ) );

        var admission = session.Controller.State.Operations.Admit( OperationSlot.ColorSample, session.Controller.UiText.Operations );
        Assert.True( admission.Accepted );
        var sample = new SampleScreen( admission.Id, new( 10, 10 ) );

        var previousContext = SynchronizationContext.Current;
        try
        {
            SynchronizationContext.SetSynchronizationContext( null );
            session.ExecuteHostEffect( sample, MacEffectHandler.Sampling );
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext( previousContext );
        }

        await Task.Run( ( ) => frameReady.SetResult( ), TestContext.Current.CancellationToken );
        var failure = await recorded.Task.WaitAsync( TimeSpan.FromSeconds( WorkerTimeoutSeconds ), TestContext.Current.CancellationToken );

        var invalid = Assert.IsType<InvalidOperationException>( failure );
        Assert.Equal( OwnerMessage, invalid.Message );
    }

    [AvaloniaFact]
    public async Task TextRecognitionContinuationCannotApplyOffOwnerThread( )
    {
        // TrySettleRecognition calls Handle(new Tick(Now)) before DeliverRecognizedTextAsync runs, so an off-thread
        // continuation is stopped by Handle's CheckOwner() before reaching DeliverRecognizedTextAsync's CheckOwner().
        var recognitionDone = new TaskCompletionSource<PreviewTextRecognitionResult>( TaskCreationOptions.None );
        var recorded = new TaskCompletionSource<Exception?>( TaskCreationOptions.RunContinuationsAsynchronously );
        using var session = new PreviewSession( )
        {
            TextRecognizer = new PendingRecognizer( recognitionDone.Task )
        };
        session.Links.Failures.SendTo( ( _, error ) => recorded.TrySetResult( error ) );

        var asset = PreviewSession.NewFrozenAsset( );
        var png = TestImages.Png( );
        session.ExecuteHostEffect( new InstallFrozenAsset( asset, png ), MacEffectHandler.Frozen );

        var admission = session.Controller.State.Operations.Admit( OperationSlot.TextRecognition, session.Controller.UiText.Operations );
        Assert.True( admission.Accepted );
        var recognize = new RecognizeText( admission.Id, asset, new( 0, 0, 8, 6 ), new( 8, 6 ), "en" );

        var previousContext = SynchronizationContext.Current;
        try
        {
            SynchronizationContext.SetSynchronizationContext( null );
            session.ExecuteHostEffect( recognize, MacEffectHandler.Recognition );
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext( previousContext );
        }

        await Task.Run( ( ) => recognitionDone.SetResult( new( Text: "hello" ) ), TestContext.Current.CancellationToken );
        var failure = await recorded.Task.WaitAsync( TimeSpan.FromSeconds( WorkerTimeoutSeconds ), TestContext.Current.CancellationToken );

        var invalid = Assert.IsType<InvalidOperationException>( failure );
        Assert.Equal( OwnerMessage, invalid.Message );
    }

    private static async Task<Exception?> RecordOwnerExceptionAsync( PreviewSession session, ChangingPlatformSettings platform, string entryPoint )
    {
        try
        {
            await Calls[entryPoint]( session, platform );

            return null;
        }
        catch ( Exception error )
        {
            return error;
        }
    }

    private static Dictionary<string, Func<PreviewSession, ChangingPlatformSettings, Task>> BuildCalls( )
    {
        var operation = new OperationId( 1 );
        var calls = new Dictionary<string, Func<PreviewSession, ChangingPlatformSettings, Task>>( );

        AddCoreCalls( calls );
        AddHostEffectCalls( calls, operation );

        return calls;
    }

    private static void AddCoreCalls( Dictionary<string, Func<PreviewSession, ChangingPlatformSettings, Task>> calls )
    {
        calls.Add( "CheckOwner", ( session, _ ) => RunSync( session.CheckOwner ) );
        calls.Add( "MarkSaved", ( session, _ ) => RunSync( ( ) => session.MarkSaved( session.Snapshot ) ) );
        calls.Add( "Restore", ( session, _ ) => RunSync( ( ) => session.Restore( session.Snapshot ) ) );
        calls.Add( "Handle", ( session, _ ) => RunSync( ( ) => session.Handle( new PointerCanceled( session.Now ) ) ) );
        calls.Add( "Execute", ( session, _ ) => RunSync( ( ) => session.Execute( CommandNames.EnterPenMode ) ) );
        calls.Add( "Apply", ( session, _ ) => RunSync( ( ) => session.Apply( Outcome.Ignored ) ) );
        calls.Add( "Resize", ( session, _ ) => RunSync( ( ) => session.Resize( new( 100, 100 ), 1 ) ) );
        calls.Add( "Render", ( session, _ ) => RunSync( ( ) => session.Render( ) ) );
        calls.Add( "RequestHide", ( session, _ ) => RunSync( session.RequestHide ) );
        calls.Add( "Suspend", ( session, _ ) => RunSync( session.Suspend ) );
        calls.Add( "Dispose", ( session, _ ) => RunSync( session.Dispose ) );
        calls.Add( "ShowRecoveryNotices", ( session, _ ) => RunSync( ( ) => session.ShowRecoveryNotices( 1 ) ) );
        calls.Add( "ApplyPreferences", ( session, _ ) => RunSync( ( ) => session.ApplyPreferences( PreviewPreferences.Defaults ) ) );
        calls.Add( "SetPassthrough", ( session, _ ) => RunSync( ( ) => session.SetPassthrough( true ) ) );
        calls.Add( "OfferRecordingRecoveryAsync", ( session, _ ) => session.OfferRecordingRecoveryAsync( ) );
        calls.Add( "ShutdownRecordingAsync", ( session, _ ) => session.ShutdownRecordingAsync( ) );
        calls.Add( "RetryScreenCapture", ( session, _ ) => RunSync( session.RetryScreenCapture ) );
        calls.Add( "OpenCaptureSettingsAsync", ( session, _ ) => session.OpenCaptureSettingsAsync( ) );
        calls.Add( "Links.OpenSavedFolderAsync", ( session, _ ) => session.Links.OpenSavedFolderAsync( Path.GetTempPath( ) ) );
        calls.Add( "Profile.PlatformLanguageChanged", ( _, platform ) => RunSync( ( ) => platform.ChangeTo( UiLanguageNames.SimplifiedChinese ) ) );
    }

    private static void AddHostEffectCalls( Dictionary<string, Func<PreviewSession, ChangingPlatformSettings, Task>> calls, OperationId operation )
    {
        calls.Add( "RunScreenCapture", ( session, _ ) => RunSync( ( ) =>
            session.ExecuteHostEffect( new CaptureScreen( operation, CaptureNames.FullArea, "file" ), MacEffectHandler.Capture ) ) );
        calls.Add( "RunCanvasEffect", ( session, _ ) =>
            session.RunCanvasEffect( new ExportCanvas( operation, session.Snapshot, session.Snapshot.Document.ActiveScene, false, false ) ) );
        calls.Add( "RunBackgroundCapture", ( session, _ ) => RunSync( ( ) =>
            session.ExecuteHostEffect( new CaptureBackground( operation, session.Snapshot.Document.ActiveScene ), MacEffectHandler.Freeze ) ) );
        calls.Add( "ApplyAuthored", ( session, _ ) => RunSync( ( ) =>
            session.ExecuteHostEffect( new ChangeInterfaceLanguage( session.Controller.State.Config ), MacEffectHandler.Preferences ) ) );
        calls.Add( "RunRegionEffect", ( session, _ ) => RunSync( ( ) =>
            session.ExecuteHostEffect( new CaptureRegionObject( operation, session.Snapshot.Document.ActiveScene, session.Controller.State.Viewport ),
                MacEffectHandler.Regions ) ) );
        calls.Add( "RunReplayEffect", ( session, _ ) => RunSync( ( ) =>
        {
            var options = new ReplayFileOptions( 0, 0, ReplaySize.Automatic, ReplayLivePage.White );
            var snapshot = session.Snapshot;
            var replay = new SaveReplay( operation, snapshot, snapshot.Document.ActiveScene, [snapshot.Document.Active],
                session.Controller.State.Viewport, ReplayFormat.Mp4, [], options, "name", "board", "page" );
            session.ExecuteHostEffect( replay, MacEffectHandler.Replay );
        } ) );
        calls.Add( "RunScreenSample", ( session, _ ) => RunSync( ( ) =>
            session.ExecuteHostEffect( new SampleScreen( operation, new( 10, 10 ) ), MacEffectHandler.Sampling ) ) );
        calls.Add( "RunTextRecognition", ( session, _ ) => RunSync( ( ) =>
        {
            var recognize = new RecognizeText( operation, PreviewSession.NewFrozenAsset( ), new( 0, 0, 8, 6 ), new( 8, 6 ), "en" );
            session.ExecuteHostEffect( recognize, MacEffectHandler.Recognition );
        } ) );
        calls.Add( "RunVectorEffect", ( session, _ ) => RunSync( ( ) =>
            session.ExecuteHostEffect( new SaveSvg( operation, session.Snapshot, [], "name", "board", false ), MacEffectHandler.Vector ) ) );
        calls.Add( "Links.RunLaunchEffect", ( session, _ ) =>
            session.Links.RunLaunchEffect( new LaunchTrayLink( operation, "open_release_page", "https://example.invalid" ) ) );
    }

    private static Task RunSync( Action action )
    {
        action( );

        return Task.CompletedTask;
    }

    private sealed class ChangingPlatformSettings( string language ) : DefaultPlatformSettings
    {
        public override string PreferredApplicationLanguage => language;

        public override event EventHandler? PreferredApplicationLanguageChanged;

        internal void ChangeTo( string value )
        {
            language = value;
            PreferredApplicationLanguageChanged?.Invoke( this, EventArgs.Empty );
        }
    }

    private sealed class DeniedCapture : IPreviewScreenCapture
    {
        public bool HasAccess => false;

        public string AccessSettingsTarget => CaptureNames.MacScreenRecordingSettings;

        public bool AuthorizeBackgroundCapture( ) => false;

        public void RememberActiveWindow( )
        {
        }

        public PreviewDesktopSnapshot? ReadDesktop( ) => null;

        public IPreviewDesktopCapture? CreateDesktop( PreviewCaptureTarget target, Size2 viewport, PreviewDesktopSnapshot? desktop ) => null;

        public Task<OperationCompletion<OperationMessage>> RunAreaAsync( PreviewCaptureTarget target, CaptureScreen request,
            PreviewCaptureJob job, PreviewCaptureAssets assets, CancellationToken stop ) =>
            Task.FromResult( OperationCompletion<OperationMessage>.Noted( WorkerNoticeId.OperationCanceled ) );

        public Task<PreviewCaptureResult> CaptureBackgroundAsync( PreviewCaptureTarget target, CancellationToken stop ) =>
            Task.FromResult( new PreviewCaptureResult( null, PreviewCaptureFailure.PermissionDenied ) );

        public Task<OperationCompletion<Rgba>> SampleAsync( PreviewCaptureTarget target, PreviewSampleLocation location,
            TimeProvider time, CancellationToken stop ) =>
            Task.FromResult( OperationCompletion<Rgba>.Noted( WorkerNoticeId.OperationCanceled ) );

        public Task<OperationCompletion<OperationMessage>> DeliverAsync( byte[] bytes, string sink, CaptureConfig config,
            CaptureName name, CancellationToken stop, bool drawings = false ) =>
            Task.FromResult( OperationCompletion<OperationMessage>.Noted( WorkerNoticeId.OperationCanceled ) );
    }

    private sealed class PendingRecognizer( Task<PreviewTextRecognitionResult> result ) : IPreviewTextRecognizer
    {
        public Task<PreviewTextRecognitionResult> RecognizeAsync( ImmutableArray<byte> png, string languages, CancellationToken stop ) => result;
    }

    private const int WorkerTimeoutSeconds = 5;
}
