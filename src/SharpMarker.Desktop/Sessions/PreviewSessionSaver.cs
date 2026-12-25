using System.Collections.Concurrent;
using System.Collections.Immutable;
using Avalonia.Threading;
using SharpMarker.Domain;
using SharpMarker.Hosting;
using SharpMarker.Interaction;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Desktop;

/// <summary>
/// Owns the preview's shared <see cref="SessionPersistence"/> instance and autosave timer on the UI thread, marshaling worker completions
/// through a queue and <see cref="Dispatcher.UIThread"/>.
/// </summary>
internal sealed partial class PreviewSessionSaver : IDisposable
{
    private static readonly TimeSpan MinimumDelay = TimeSpan.FromMilliseconds( 1 );

    private static readonly TimeSpan BlockedRetry = TimeSpan.FromSeconds( 1 );

    private readonly PreviewSession _session;

    private readonly IPreviewSessionSaverHost _host;

    private readonly TimeProvider _time;

    private readonly ConcurrentQueue<OwnerResult> _completions = new( );

    private SessionPersistence? _persistence;

    private ITimer? _timer;

    private TaskCompletionSource? _activeSave;

    private TaskCompletionSource<WorkerNotice?>? _queuedReport;

    private Task _fileWork = Task.CompletedTask;

    private ImmutableDictionary<AssetId, byte[]> _syncedAssets = ImmutableDictionary<AssetId, byte[]>.Empty;

    private ImmutableArray<RecentSessionItem> _recent = [];

    private SaveRequest? _running;

    private SaveRequest? _queued;

    private Session? _cleanSnapshot;

    private long _generation;

    private long _timerEpoch;

    private int _drainScheduled;

    private bool _wasBlocked;

    private bool _disposed;

    internal PreviewSessionSaver( PreviewSession session, IPreviewSessionSaverHost host )
    {
        ArgumentNullException.ThrowIfNull( session );
        ArgumentNullException.ThrowIfNull( host );

        _session = session;
        _host = host;
        _time = session.Time;
    }

    internal SessionPersistence? Persistence => _persistence;

    internal Task SessionWork
    {
        get
        {
            var save = _activeSave?.Task;
            if ( save is null || save.IsCompleted )
            {
                return _fileWork;
            }

            return _fileWork.IsCompleted ? save : Task.WhenAll( save, _fileWork );
        }
    }

    internal void TrackFileWork( Task work ) => _fileWork = work;

    internal bool OwnsPath( string path ) => _persistence?.OwnedPath is { } owned && SessionStore.PathComparer.Equals( owned, path );

    internal StoredSession Capture( Session snapshot )
    {
        var files = _host.SessionFiles;
        if ( !files.IsRecoveredNamed && _persistence is { OwnedPath: not null } persistence )
        {
            return persistence.RetainSnapshot( snapshot );
        }

        return files.Capture( snapshot );
    }

    internal void SyncSettings( )
    {
        if ( _persistence is not { } persistence )
        {
            return;
        }

        var config = _session.Controller.State.Config;
        persistence.Settings = config.Session;
        persistence.RuntimeUndoLimit = config.Drawing.UndoLimit;
    }

    internal void Observe( )
    {
        if ( _disposed )
        {
            StopTimer( );

            return;
        }

        if ( !TryPrepareForObserve( ) || _persistence is not { } persistence )
        {
            StopTimer( );

            return;
        }

        SyncSettings( );
        SyncPendingAssets( persistence );
        var snapshot = _session.Snapshot;
        persistence.Observe( snapshot, _session.Controller.MissingImages );
        RecordCleanSnapshot( persistence, snapshot );
        ScheduleFromPersistence( persistence );
    }

    internal void Resume( )
    {
        if ( _disposed || _timer is not null || !_host.CanAutosave || IsCleanIdle || _host.AutosaveBlocked )
        {
            return;
        }

        Observe( );
    }

    private bool IsCleanIdle =>
        !_session.HasChanges &&
        _persistence is { Dirty: false, Saving: false, SaveFailed: false, OpenedBackup: null } &&
        ReferenceEquals( _session.Snapshot, _cleanSnapshot ) &&
        ReferenceEquals( _session.ImageAssets, _syncedAssets ) &&
        _session.Controller.MissingImages.IsDefaultOrEmpty;

    private void RecordCleanSnapshot( SessionPersistence persistence, Session snapshot )
    {
        var isClean = !_session.HasChanges &&
            persistence is { Dirty: false, Saving: false, SaveFailed: false, OpenedBackup: null } &&
            ReferenceEquals( _session.ImageAssets, _syncedAssets ) &&
            _session.Controller.MissingImages.IsDefaultOrEmpty;

        _cleanSnapshot = isClean ? snapshot : null;
    }

    internal void OnStateApplied( )
    {
        if ( _disposed || !_wasBlocked || _host.AutosaveBlocked )
        {
            return;
        }

        _wasBlocked = false;
        Check( );
    }

    internal bool Check( )
    {
        StopTimer( );
        if ( _disposed || !TryPrepareForObserve( ) || _persistence is not { } persistence )
        {
            return false;
        }

        SyncSettings( );
        SyncPendingAssets( persistence );
        persistence.Observe( _session.Snapshot, _session.Controller.MissingImages );
        if ( persistence.NextDelay( gesture: false ) is not { } delay )
        {
            _wasBlocked = false;

            return false;
        }

        var blocked = _host.AutosaveBlocked;
        if ( delay > TimeSpan.Zero || blocked )
        {
            _wasBlocked = blocked;
            ArmTimer( delay > TimeSpan.Zero ? delay : BlockedRetry );

            return true;
        }

        _wasBlocked = false;
        _host.StartAutosave( _session.Controller.PersistenceSnapshot );

        return true;
    }

    internal void StopTimer( )
    {
        _timerEpoch++;
        _timer?.Dispose( );
        _timer = null;
    }

    internal void MarkAutosaved( Session snapshot )
    {
        StopTimer( );
        if ( _disposed || _host.CurrentSessionFiles is not { } files )
        {
            return;
        }

        var path = files.ResolvedDefaultPath;
        if ( path is null || files.IsRecoveredNamed )
        {
            return;
        }

        ReplacePersistence( SessionStore.ResolvePath( path ), snapshot, files.DefaultOwnershipFor( path ) );
    }

    internal Task<SaveOutcome> SaveAsync( Session snapshot, bool explicitFile, bool force = false )
    {
        if ( _disposed || _host.Quitting || !_host.ProfileAvailable )
        {
            return Task.FromResult( new SaveOutcome( Saved: false, Failure: null ) );
        }

        var files = _host.SessionFiles;
        if ( files.IsRecoveredNamed )
        {
            return Task.FromResult( new SaveOutcome( Saved: false, Failure: null ) );
        }

        EnsurePersistenceForSave( files );
        if ( _persistence is not { } persistence )
        {
            return Task.FromResult( new SaveOutcome( Saved: false, Failure: null ) );
        }

        if ( OperatingSystem.IsWindows( ) && !files.DefaultReady && files.IsDefault( persistence.ActivePath ) )
        {
            return Task.FromResult( new SaveOutcome( Saved: false, Failure: null ) );
        }

        SyncSettings( );
        SyncPendingAssets( persistence );
        persistence.Observe( snapshot, _session.Controller.MissingImages );
        _cleanSnapshot = null;

        if ( !explicitFile && !force && !persistence.Saving && !persistence.Dirty )
        {
            return Task.FromResult( new SaveOutcome( Saved: true, Failure: null ) );
        }

        var isExplicit = explicitFile || force;
        var request = new SaveRequest( _generation, explicitFile, _session.Snapshot.Info.Id, snapshot, _session.Controller );
        if ( persistence.Saving )
        {
            if ( !isExplicit )
            {
                return WaitForActiveSaveAsync( );
            }

            // SessionPersistence keeps the first queued completion source when coalescing requests.
            var queuedReport = _queuedReport ??= new( TaskCreationOptions.RunContinuationsAsynchronously );
            _queued = request with { Explicit = (_queued?.Explicit ?? false) || explicitFile };
            EnsureActiveSave( );
            persistence.Save( snapshot, force: true, queuedReport );

            return WaitForExplicitAsync( queuedReport.Task );
        }

        TaskCompletionSource<WorkerNotice?>? report = null;
        if ( isExplicit )
        {
            report = new( TaskCreationOptions.RunContinuationsAsynchronously );
        }

        StopTimer( );
        _running = request;
        EnsureActiveSave( );
        persistence.Save( snapshot, force: report is not null, report );

        if ( report is not null )
        {
            return WaitForExplicitAsync( report.Task );
        }

        return WaitForActiveSaveAsync( );
    }

    internal Task WaitForSaveAsync( ) => _activeSave?.Task ?? Task.CompletedTask;

    public void Dispose( )
    {
        _disposed = true;
        StopTimer( );
        _generation++;
        DrainAndDisposeQueue( );
        AbandonQueuedReport( );
        _persistence?.Dispose( );
        _persistence = null;
        _running = null;
        _queued = null;
        _cleanSnapshot = null;
        _activeSave?.TrySetResult( );
        _activeSave = null;
    }

    private void Post( OwnerResult result )
    {
        if ( _disposed )
        {
            result.Dispose( );

            return;
        }

        _completions.Enqueue( result );
        if ( Interlocked.Exchange( ref _drainScheduled, 1 ) == 0 )
        {
            Dispatcher.UIThread.Post( ( ) =>
            {
                Interlocked.Exchange( ref _drainScheduled, 0 );
                Drain( );
            } );
        }
    }

    private void HandleResult( OwnerResult result )
    {
        using ( result )
        {
            if ( _disposed || _persistence is not { } persistence )
            {
                return;
            }

            if ( result is PendingAssetsChecked checkedAssets )
            {
                if ( persistence.Accept( checkedAssets, _session.Snapshot ) )
                {
                    _session.Controller.RemoveMissingImages( checkedAssets.Unreached );
                }

                return;
            }

            if ( result is SaveCompleted saved )
            {
                HandleSaveCompleted( persistence, saved );
            }
        }
    }

    private void HandleSaveCompleted( SessionPersistence persistence, SaveCompleted saved )
    {
        var completed = _running;
        _running = null;
        var notice = persistence.Accept( saved );
        if ( persistence.Saving && _queued is { } queued )
        {
            _running = queued with { Snapshot = _session.Snapshot };
            _queued = null;
            _queuedReport = null;
        }
        else if ( !persistence.Saving )
        {
            AbandonQueuedReport( );
            _queued = null;
        }

        var isCurrent = IsCurrentRequest( completed );
        if ( isCurrent && saved.Result.Active is { } active )
        {
            _host.SessionFiles.SyncActive( active );
            if ( saved.Result.Success )
            {
                _session.ImagesPersisted( active.Value );
                _syncedAssets = _session.ImageAssets;
            }

            _host.OnSaveAccepted( completed!.Snapshot, saved.Result, saved.Recent, saved.DamagedCopies, completed.Explicit,
                completed.DrawingId, active.Value.Session.Info );
        }
        else if ( isCurrent && notice is not null && !saved.Result.Success )
        {
            _session.Controller.Tell( notice.Format( _session.Controller.UiText ) );
        }

        if ( !persistence.Saving )
        {
            var finished = _activeSave;
            _activeSave = null;
            finished?.TrySetResult( );
            Observe( );
        }
    }

    private bool IsCurrentRequest( SaveRequest? completed ) =>
        completed is not null &&
        completed.Generation == _generation &&
        ReferenceEquals( completed.Controller, _session.Controller ) &&
        !_host.Quitting;

    private void EnsureActiveSave( ) => _activeSave ??= new( TaskCreationOptions.RunContinuationsAsynchronously );

    private sealed record SaveRequest( long Generation, bool Explicit, Guid DrawingId, Session Snapshot, InteractionController Controller );
}

internal readonly record struct SaveOutcome( bool Saved, string? Failure );
