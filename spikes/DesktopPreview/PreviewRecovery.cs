using Avalonia.Threading;
using SharpMarker.Domain;
using SharpMarker.Services.Persistence;

namespace SharpMarker.DesktopPreview;

/// <summary>
/// Automatic recovery of the panel's drawing: the recovery store and its snapshots, the delayed checkpoint, the start's restore and adoption of
/// the last drawing, the retry while another instance owns the default session file, and the notices of earlier copies.
/// </summary>
internal sealed partial class PreviewRecovery : IDisposable
{
    private readonly IPreviewRecoveryHost _host;

    private readonly PreviewSession _session;

    private readonly PreviewLifecycleCoordinator _lifecycle;

    private readonly bool _profileAvailable;

    private readonly bool _windowedSample;

    private readonly bool _revealRecoveredInk;

    private readonly TimeProvider _time;

    private readonly PreviewDiagnosticLog? _diagnosticLog;

    private PreviewRecoveryStore? _store;

    private PreviewRecoverySnapshot? _pendingRecovery;

    private IDisposable? _recoveryTimer;

    private Task<bool>? _recoveryWrite;

    private Task? _closing;

    private long _recoveryRevision;

    private RecoveryStart _recoveryStart;

    private Session? _windowsStartupDrawing;

    private string? _windowsStartupPath;

    private Session? _discardedDefaultDrawing;

    private bool _reportedArchivedCheckpoint;

    private bool _restoredDirtyCheckpoint;

    private bool _startedWithDeferredCheckpoint;

    internal PreviewRecovery( IPreviewRecoveryHost host, PreviewSession session, PreviewLifecycleCoordinator lifecycle,
        PreviewSettingsQueue settingsSaves, bool profileAvailable, bool windowedSample, bool revealRecoveredInk, TimeProvider time,
        PreviewDiagnosticLog? diagnosticLog )
    {
        _host = host;
        _session = session;
        _lifecycle = lifecycle;
        _settingsSaves = settingsSaves;
        _profileAvailable = profileAvailable;
        _windowedSample = windowedSample;
        _revealRecoveredInk = revealRecoveredInk;
        _time = time;
        _diagnosticLog = diagnosticLog;
    }

    /// <summary>The panel's line that tells what recovery restored or saved last.</summary>
    private string Status
    {
        get => _host.RecoveryStatus;
        set => _host.RecoveryStatus = value;
    }

    internal RecoveryStart Start => _recoveryStart;

    /// <summary>Waits for a busy action, then reopens the last recovery copy and toolbar position. Only unsaved ink shows, in Pass through.</summary>
    internal Task InitializeAsync( ) => _host.RunWhenIdleAsync( StartRecoveryAsync );

    internal async Task<bool> FlushAsync( bool discardPrevious = false, bool discardCurrentDrawing = false )
    {
        StopRecoveryTimer( );
        _pendingRecovery = null;
        if ( _store is not { } recovery || _host.Quitting || !discardCurrentDrawing && !CanCheckpointRecovery )
        {
            return true;
        }

        if ( _recoveryWrite is { } writing )
        {
            await writing;
        }

        if ( _host.Quitting )
        {
            return false;
        }

        if ( discardCurrentDrawing && !CanCheckpointRecovery && !ShouldRecordDiscard( recovery ) )
        {
            return true;
        }

        var snapshot = CurrentRecoverySnapshot( );
        _recoveryWrite = WriteRecoveryAsync( snapshot, discardPrevious || discardCurrentDrawing );

        return await _recoveryWrite;
    }

    internal void Schedule( )
    {
        _host.ScheduleSessionAutosave( );
        if ( _recoveryClosed || _store is null || _host.Busy || _host.Quitting || !_session.Controller.State.Config.Session.Save ||
             !CanCheckpointRecovery || OperatingSystem.IsWindows( ) && !ChangedSinceStartup )
        {
            return;
        }

        _pendingRecovery = CurrentRecoverySnapshot( );
        ArmRecoveryTimer( );
    }

    /// <summary>
    /// Saves the named drawing that the start reopened to its file, for Save session. Unlike Save drawing it neither hides the ink nor shows
    /// the controls, so drawing goes on. While another action holds the panel, the save is refused with a notice on the drawing.
    /// </summary>
    internal async Task SaveReopenedDrawingAsync( Func<Task> save )
    {
        if ( _host.Busy )
        {
            _session.Controller.Tell( BusySaveRefusal );

            return;
        }

        _host.BeginBusy( );
        try
        {
            await save( );
        }
        finally
        {
            _host.EndBusy( );
            if ( !_host.Quitting )
            {
                _host.UpdateDrawingStatus( );
                Schedule( );
            }
        }
    }

    internal Task CloseAsync( bool forQuit = false )
    {
        var closing = _closing ??= DrainAndCloseAsync( );

        return forQuit ? WaitForQuitDrainAsync( closing ) : closing;
    }

    private async Task WaitForQuitDrainAsync( Task closing )
    {
        try
        {
            await closing.WaitAsync( TimeSpan.FromSeconds( RecoveryShutdownTiming.DrainSeconds ), _time );
        }
        catch ( TimeoutException )
        {
            // Quit can proceed while an in-flight recovery read finishes and releases its lease.
        }
    }

    private async Task DrainAndCloseAsync( )
    {
        StopRecoveryLeaseRetry( );
        StopRecoveryTimer( );
        _pendingRecovery = null;

        // A worker can hold the lease before its store reaches the UI thread. The attempt tasks still carry their own outcomes.
        await Task
            .WhenAll( _startup, LeaseRetry )
            .ConfigureAwait( ConfigureAwaitOptions.ContinueOnCapturedContext | ConfigureAwaitOptions.SuppressThrowing );

        if ( _store is { } recovery )
        {
            _store = null;
            await CloseWithDiagnosticsAsync( recovery, _diagnosticLog );
        }
    }

    public void Dispose( ) => _ = CloseAsync( );

    /// <summary>
    /// Closes a store during shutdown or after a failed open. A failure goes to the host's diagnostic log, since an installed Windows
    /// launch has no console, or else to <paramref name="console"/> or standard error.
    /// </summary>
    internal static async Task CloseWithDiagnosticsAsync( IAsyncDisposable store, PreviewDiagnosticLog? log, TextWriter? console = null )
    {
        try
        {
            await store.DisposeAsync( );
        }
        catch ( Exception error ) when ( error is not OutOfMemoryException )
        {
            if ( log is not null )
            {
                log( CloseFailureEvent, error );
            }
            else
            {
                await (console ?? Console.Error).WriteLineAsync( $"The recovery store could not be closed: {error}" );
            }
        }
    }

    /// <summary>Checkpoints and closes the adopted store synchronously before logout or restart.</summary>
    internal void CloseForSystemShutdown( )
    {
        // The dispatcher is inside the native shutdown callback. Pending attempts need it to finish and cannot be drained here.
        StopRecoveryLeaseRetry( );
        StopRecoveryTimer( );
        _pendingRecovery = null;
        if ( _store is { } recovery )
        {
            _store = null;
            if ( CanCheckpointRecovery )
            {
                SaveRecoveryBeforeShutdown( recovery );
            }
            else
            {
                recovery.DisposeAsync( ).AsTask( ).GetAwaiter( ).GetResult( );
            }
        }
    }

    // The store continues off the owner thread, so waiting for it here cannot deadlock.
    private void SaveRecoveryBeforeShutdown( PreviewRecoveryStore recovery )
    {
        try
        {
            using var retained = _host.SessionFiles.Capture( _session.Snapshot );
            recovery
                .SaveAsync( CurrentRecoverySnapshot( ) with { Retained = retained, NewAssets = _session.ImageAssets }, historyPolicy: RecoveryHistoryPolicy )
                .GetAwaiter( )
                .GetResult( );
        }
        catch ( Exception error ) when ( PreviewFileIO.IsFileActionError( error ) )
        {
            Console.Error.WriteLine( error );
        }
        finally
        {
            recovery
                .DisposeAsync( )
                .AsTask( )
                .GetAwaiter( )
                .GetResult( );
        }
    }

    private void ArmRecoveryTimer( )
    {
        _recoveryTimer ??= DispatcherTimer.RunOnce( SavePendingRecovery, TimeSpan.FromSeconds( RecoveryDelaySeconds ) );
    }

    private void SavePendingRecovery( )
    {
        _recoveryTimer = null;
        if ( !_session.Controller.State.Config.Session.Save )
        {
            _pendingRecovery = null;

            return;
        }

        if ( _host.Busy || _host.Quitting || _recoveryWrite is { IsCompleted: false } )
        {
            return;
        }

        var snapshot = _pendingRecovery;
        _pendingRecovery = null;
        if ( snapshot is not null )
        {
            _recoveryWrite = WriteRecoveryAsync( snapshot );
        }
    }

    private async Task<bool> WriteRecoveryAsync( PreviewRecoverySnapshot snapshot, bool discardPrevious = false )
    {
        var store = _store;
        if ( store is null )
        {
            return true;
        }

        try
        {
            using var retained = _host.SessionFiles.Capture( snapshot.Drawing );
            await store.SaveAsync( snapshot with { Retained = retained, NewAssets = _session.ImageAssets }, discardPrevious, RecoveryHistoryPolicy );
            if ( discardPrevious && !snapshot.HasChanges )
            {
                _restoredDirtyCheckpoint = false;
            }

            if ( !_host.Quitting )
            {
                ReportSavedRecovery( store );
            }

            return true;
        }
        catch ( Exception error ) when ( PreviewFileIO.IsFileActionError( error ) )
        {
            if ( !_host.Quitting )
            {
                Status = "Recovery could not be saved. Use Save drawing. " + error.Message;
            }

            Console.Error.WriteLine( error );

            return false;
        }
        finally
        {
            if ( _pendingRecovery is not null && !_host.Quitting && !_host.Busy )
            {
                ArmRecoveryTimer( );
            }
        }
    }

    private void ReportSavedRecovery( PreviewRecoveryStore store )
    {
        if ( !_reportedArchivedCheckpoint && store.ArchivedCheckpoint is { } earlier )
        {
            _reportedArchivedCheckpoint = true;
            AddRecoveryNotice( earlier );
            Status = "Earlier drawing archived as " + Path.GetFileName( earlier.Path ) + ". New recovery copy saved.";

            return;
        }

        Status = "Recovery copy saved automatically. Save drawing updates your named file.";
    }

    private PreviewRecoverySnapshot CurrentRecoverySnapshot( )
    {
        var drawing = _session.Snapshot;
        var path = _host.DrawingPath;
        var hasChanges = _session.HasChanges;
        var discarded = path is null && !hasChanges && IsSameDrawing( _discardedDefaultDrawing, drawing );

        return RecoverySnapshot( drawing, path, hasChanges, discarded );
    }

    private PreviewRecoverySnapshot RecoverySnapshot( Session drawing, string? path, bool hasChanges, bool discarded = false )
    {
        var revision = checked(++_recoveryRevision);
        if ( !OperatingSystem.IsWindows( ) && !discarded )
        {
            return new( revision, drawing, path, hasChanges );
        }

        return new( revision, drawing, path ?? _host.SessionFiles.DefaultPath, hasChanges ) { IsDefault = path is null, Discarded = discarded };
    }

    private SessionStorePolicy? RecoveryHistoryPolicy => OperatingSystem.IsWindows( ) ? SessionStorePolicy.From( _session.Controller.State.Config ) : null;

    private bool ChangedSinceStartup => !IsSameDrawing( _windowsStartupDrawing, _session.Snapshot ) ||
        !SessionStore.PathComparer.Equals( _host.DrawingPath, _windowsStartupPath );

    private bool HasWorkDuringRecoveryWait => !_windowedSample && _session.HasChanges || ChangedSinceStartup ||
        _session.Controller.HasGesture || _session.Controller.Router.AcceptsText;

    private bool CanCheckpointRecovery => !OperatingSystem.IsWindows( ) ||
        _session.Controller.State.Config.Session.Save && (_session.HasChanges || ChangedSinceStartup);

    /// <summary>
    /// Records the Quit choice in both recovery copies, so a damaged primary cannot bring back what was saved or discarded. A failed write
    /// is reported in the status and log but never keeps the app open.
    /// </summary>
    internal async Task RetainForQuitAsync( UnsavedDecision decision )
    {
        if ( decision != UnsavedDecision.Discard || _store is not { } recovery )
        {
            await FlushAsync( discardPrevious: true );

            return;
        }

        StopRecoveryTimer( );
        _pendingRecovery = null;
        if ( _recoveryWrite is { } writing )
        {
            await writing;
        }

        if ( !ShouldRecordDiscard( recovery ) )
        {
            return;
        }

        var previousPath = _host.DrawingPath;
        var windows = OperatingSystem.IsWindows( );

        var retained = await DrawingAfterDiscardAsync( );

        var snapshot = RecoverySnapshot( retained.Drawing, windows ? previousPath : retained.Path,
            hasChanges: false, discarded: windows || previousPath is null );

        await WriteRecoveryAsync( snapshot, discardPrevious: true );
    }

    private bool ShouldRecordDiscard( PreviewRecoveryStore recovery ) => !OperatingSystem.IsWindows( ) ||
        _restoredDirtyCheckpoint || recovery.HasWrittenDirtyCheckpoint ||
        CanCheckpointRecovery && (!_startedWithDeferredCheckpoint || recovery.ArchivedCheckpoint is not null);

    private async Task<(Session Drawing, string? Path)> DrawingAfterDiscardAsync( )
    {
        var path = _host.DrawingPath;
        if ( path is not null )
        {
            try
            {
                var saved = await _host.ReadSavedDrawingAsync( path );

                return (saved, path);
            }
            catch ( Exception error ) when ( PreviewFileIO.IsFileActionError( error ) )
            {
                Console.Error.WriteLine( "The saved drawing was unavailable while discarding unsaved recovery: " + error.Message );
            }
        }

        return (_session.Controller.CreateSession( "Default" ), null);
    }

    private void StopRecoveryTimer( )
    {
        _recoveryTimer?.Dispose( );
        _recoveryTimer = null;
    }

    internal Session WithRestoreTools( Session drawing )
    {
        if ( _session.Controller.State.Config.Session.RestoreToolState )
        {
            return drawing;
        }

        return drawing with { Tools = _session.Snapshot.Tools, RecentColors = _session.Snapshot.RecentColors };
    }

    /// <summary>Whether two snapshots share their document and undo histories, so nothing was drawn or undone between them.</summary>
    internal static bool IsSameDrawing( Session? left, Session right ) =>
        left is not null && ReferenceEquals( left.Document, right.Document ) && ReferenceEquals( left.Histories, right.Histories );

    /// <summary>The diagnostic event for a store close that failed during shutdown or cleanup after a failed open.</summary>
    internal const string CloseFailureEvent = "preview.recovery-close";

    private const int RecoveryDelaySeconds = 1;

    private const string BusySaveRefusal = "Could not save the session: finish the open file action or dialog first, then try again.";
}

internal static class RecoveryShutdownTiming
{
    internal const int DrainSeconds = 2;
}

/// <summary>Startup holds the panel while restoring and can wait for a temporarily unreadable profile before trying again.</summary>
internal enum RecoveryStart
{
    NotStarted,
    AwaitingProfile,
    AwaitingLease,
    Restoring,
    Finished
}
