using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Interaction;

namespace SharpMarker.App.Mac.Tests;

public sealed class ScreenRecordingLifetimeTests
{
    [AvaloniaFact]
    public async Task ChooserRestoresAcquisitionBeforeTheFirstFrameAndUnexpectedStopSavesOnTheOwner( )
    {
        using var files = PreviewTemporaryDirectory.ForExports( );
        var native = new RecordingTestBackend { HoldFirstFrame = true };
        using var session = Session( files, native );
        var lease = new RecordingTestLease( );
        session.AcquisitionRequested += ( ) => lease;
        Begin( session );
        await native.Started.Task;

        Assert.Equal( RecordingPhase.Starting, session.Controller.State.Recording );
        Assert.True( lease.Released );

        native.Stream.FirstFrame.SetResult( );
        await session.RecordingWork;
        Assert.Equal( RecordingPhase.Recording, session.Controller.State.Recording );
        Assert.True( lease.Released );
        await Task.Run( ( ) => native.Ended!( ) );
        EditingTestHost.Pump( );
        await session.RecordingWork;
        Assert.Equal( RecordingPhase.Idle, session.Controller.State.Recording );
        Assert.Single( Directory.GetFiles( files.File( "saved" ) ) );
        await session.ShutdownRecordingAsync( );
    }

    [AvaloniaFact]
    public async Task RestoreAcquisitionIgnoresMissingOperationsAndChecksTheOwnerThread( )
    {
        using var session = new PreviewSession( );
        using var runner = new PreviewOperationRunner( session, TimeProvider.System );

        runner.RestoreAcquisition( new OperationId( 999 ) );

        await Task.Run( ( ) => Assert.Throws<InvalidOperationException>( ( ) => runner.RestoreAcquisition( new OperationId( 999 ) ) ) );
    }

    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task HiddenStartIsAbandonedEvenAfterAnUnboundedChoice( bool expire )
    {
        using var files = PreviewTemporaryDirectory.ForExports( );
        var native = new RecordingTestBackend { HoldFirstFrame = true };
        var time = new ReadinessTestTime( );
        using var session = Session( files, native, time );
        Begin( session );
        await native.Started.Task;

        var starting = session.RecordingWork;
        if ( expire )
        {
            // Linux keeps this choosing operation unbounded until its first frame, including after the chooser closes.
            time.Advance( ExpiredStartMilliseconds );
            EditingTestHost.Pump( );
            Assert.Equal( RecordingPhase.Starting, session.Controller.State.Recording );
        }

        session.Suspend( );

        await starting;
        await session.RecordingWork;
        Assert.Equal( RecordingPhase.Idle, session.Controller.State.Recording );
        Assert.Equal( 1, native.Stream.Stops );
        Assert.Empty( Directory.GetDirectories( files.File( "takes" ) ) );
        await session.ShutdownRecordingAsync( );
    }

    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task ReplacementOrDisposalStopsNativeOwnershipAndRejectsLateEnd( bool dispose )
    {
        using var files = PreviewTemporaryDirectory.ForExports( );
        var native = new RecordingTestBackend( );
        var session = Session( files, native );
        Begin( session );
        await native.Started.Task;

        await session.RecordingWork;
        var ended = native.Ended!;
        if ( dispose )
        {
            session.Dispose( );
        }
        else
        {
            session.Restore( session.Snapshot );
        }

        await session.RecordingCleanup;
        await Task.Run( ended );
        EditingTestHost.Pump( );
        Assert.Equal( 1, native.Stream.Stops );
        Assert.False( Directory.Exists( files.File( "saved" ) ) );
        if ( !dispose )
        {
            Assert.True( session.Controller.State.UnfinishedRecording );
            Assert.Equal( RecordingPhase.Idle, session.Controller.State.Recording );
            session.Dispose( );
        }

        await session.RecordingCleanup;
    }

    [AvaloniaFact]
    public async Task HidingKeepsTheRecordingRunningAndEscapeFromTheCanvasSavesIt( )
    {
        using var files = PreviewTemporaryDirectory.ForExports( );
        var native = new RecordingTestBackend( );
        using var session = Session( files, native );
        Begin( session );
        await native.Started.Task;

        await session.RecordingWork;
        session.Suspend( );
        Assert.Equal( RecordingPhase.Recording, session.Controller.State.Recording );
        Assert.Equal( 0, native.Stream.Stops );

        session.Handle( new KeyEvent( session.Now, KeyCode.Escape, "", true, false, Modifiers.None ) );
        await session.RecordingWork;

        Assert.Equal( RecordingPhase.Idle, session.Controller.State.Recording );
        Assert.Equal( 1, native.Stream.Stops );
        await session.ShutdownRecordingAsync( );
    }

    [AvaloniaFact]
    public async Task FailedStopReoffersRecoveryAndDiscardRemovesIt( )
    {
        using var files = PreviewTemporaryDirectory.ForExports( );
        var native = new RecordingTestBackend { FailRemux = true };
        using var session = Session( files, native );
        Begin( session );
        await native.Started.Task;

        await session.RecordingWork;
        session.Execute( CommandNames.RecordScreen );
        await session.RecordingWork;
        Assert.True( session.Controller.State.UnfinishedRecording );
        session.Execute( CommandNames.DiscardRecording );
        Assert.True( session.Controller.State.UnfinishedRecording );
        Assert.NotEmpty( Directory.GetDirectories( files.File( "takes" ) ) );
        Assert.Contains( session.Controller.Build( ), node => node.Payload is WidgetVisual { Label: "Delete the unfinished recording?" } );

        var delete = Assert.Single( session.Controller.Build( ).Where( node => node.Payload is WidgetVisual { Label: "Delete" } ) );
        session.Handle( new PointerButton( session.Now, delete.Bounds.Center, MouseButton.Left, true, Modifiers.None ) );
        session.Handle( new PointerButton( session.Now, delete.Bounds.Center, MouseButton.Left, false, Modifiers.None ) );
        await session.RecordingWork;
        Assert.False( session.Controller.State.UnfinishedRecording );
        Assert.Empty( Directory.GetDirectories( files.File( "takes" ) ) );
        await session.ShutdownRecordingAsync( );
    }

    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task ReplacementOrDisposalAbandonsPendingFirstFrame( bool dispose )
    {
        using var files = PreviewTemporaryDirectory.ForExports( );
        var native = new RecordingTestBackend { HoldFirstFrame = true };
        using var session = Session( files, native );
        Begin( session );
        await native.Started.Task;

        var starting = session.RecordingWork;
        if ( dispose )
        {
            session.Dispose( );
        }
        else
        {
            session.Restore( session.Snapshot );
        }

        await starting;
        await session.RecordingCleanup;
        native.Stream.FirstFrame.TrySetResult( );
        native.Ended!( );
        EditingTestHost.Pump( );
        Assert.Equal( 1, native.Stream.Stops );
        Assert.Empty( Directory.GetDirectories( files.File( "takes" ) ) );
    }

    [AvaloniaFact]
    public async Task UnexpectedEndBeforeFirstFrameIsSavedAfterStartCompletes( )
    {
        using var files = PreviewTemporaryDirectory.ForExports( );
        var native = new RecordingTestBackend { HoldFirstFrame = true };
        using var session = Session( files, native );
        Begin( session );
        await native.Started.Task;

        native.Ended!( );
        EditingTestHost.Pump( );
        native.Stream.FirstFrame.SetResult( );
        await session.RecordingWork;
        await session.RecordingWork;
        Assert.Equal( RecordingPhase.Idle, session.Controller.State.Recording );
        Assert.Single( Directory.GetFiles( files.File( "saved" ) ) );
        await session.ShutdownRecordingAsync( );
    }

    [AvaloniaFact]
    public async Task DiscardFailureFromThePreviousControllerCannotReplaceTheNewNotice( )
    {
        using var files = PreviewTemporaryDirectory.ForExports( );
        var blocked = files.File( "blocked" );
        File.WriteAllText( blocked, "file" );

        using var session = new PreviewSession( new PreviewSessionServices
        {
            ScreenRecording = new PreviewScreenRecording( blocked, new RecordingTestBackend( ), files.Root )
        } );

        session.Apply( Outcome.With( new DiscardScreenRecording( ) ) );
        var work = session.RecordingWork;
        session.Restore( session.Snapshot );
        session.Controller.Tell( "Replacement notice" );
        await work;
        Assert.Equal( "Replacement notice", session.Controller.State.Notices.Text );
        session.Dispose( );
        await session.RecordingCleanup;
    }

    [AvaloniaFact]
    public async Task SuccessfulPermissionRetryNotifiesTheControlsToRetireTheDenial( )
    {
        using var files = PreviewTemporaryDirectory.ForExports( );
        var native = new RecordingTestBackend { Granted = false };
        using var session = Session( files, native );
        Begin( session );
        await session.RecordingWork;
        Assert.True( session.CapturePermissionDenied );
        var cleared = false;
        session.HostNoticeChanged += _ => cleared |= !session.CapturePermissionDenied;

        native.Granted = true;
        session.RetryScreenCapture( );
        session.Handle( new KeyEvent( session.Now, KeyCode.Enter, "", true, false, Modifiers.None ) );
        await session.RecordingWork;
        Assert.False( session.CapturePermissionDenied );
        Assert.True( cleared );
        await session.ShutdownRecordingAsync( );
    }

    internal static void Begin( PreviewSession session )
    {
        session.Execute( CommandNames.RecordScreen );
        session.Handle( new KeyEvent( session.Now, KeyCode.Enter, "", true, false, Modifiers.None ) );
    }

    internal static PreviewSession Session( PreviewTemporaryDirectory files, RecordingTestBackend native, TimeProvider? time = null )
    {
        var session = new PreviewSession( new PreviewSessionServices
        {
            Time = time ?? new ReadinessTestTime( ),
            Launcher = new PreviewLauncher( ( _, _ ) => Task.CompletedTask ),
            ScreenRecording = new PreviewScreenRecording( files.File( "takes" ), native, files.Root )
        } )
        {
            RecordingDisplayRequested = ( _, _ ) => Task.FromResult<PreviewCaptureTarget?>( ScreenCaptureTests.PreviewTarget )
        };
        var config = PreviewProfile.DefaultConfig with { Capture = ScreenRecordingServiceTests.Capture( files ) };
        session.ApplyPreferences( PreviewPreferences.Defaults with { Authored = config } );

        return session;
    }

    private sealed class RecordingTestLease : IDisposable
    {
        internal bool Released { get; private set; }

        public void Dispose( ) => Released = true;
    }

    private const int ExpiredStartMilliseconds = 901000;
}
