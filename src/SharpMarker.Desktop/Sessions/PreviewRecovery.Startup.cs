using SharpMarker.Domain;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Desktop;

internal sealed partial class PreviewRecovery
{
    private Task _startup = Task.CompletedTask;

    private Task StartRecoveryAsync( )
    {
        if ( !CanStartRecovery )
        {
            return Task.CompletedTask;
        }

        _startup = RestoreRecoveryAsync( );

        return _startup;
    }

    private bool CanStartRecovery =>
        !_recoveryClosed && !_host.Quitting && _recoveryStart is RecoveryStart.NotStarted or RecoveryStart.AwaitingProfile;

    private async Task RestoreRecoveryAsync( )
    {
        if ( !_profileAvailable )
        {
            _recoveryStart = RecoveryStart.Finished;
            Status = Text.ProfileUnavailable;

            return;
        }

        if ( OperatingSystem.IsWindows( ) && _recoveryStart == RecoveryStart.NotStarted )
        {
            _windowsStartupDrawing = _session.Snapshot;
            _windowsStartupPath = _host.DrawingPath;
        }

        var keepCurrentDrawing = OperatingSystem.IsWindows( ) && HasWorkDuringRecoveryWait;
        _recoveryStart = RecoveryStart.Restoring;
        _host.BeginBusy( );
        if ( !keepCurrentDrawing )
        {
            _host.HideOverlay( );
        }

        var revealEpoch = _lifecycle.Epoch;
        Status = Text.Restoring;
        var showInk = false;

        try
        {
            await _host.LoadProfileAsync( );
            if ( OperatingSystem.IsWindows( ) && !await ResolveWindowsDefaultAsync( ) )
            {
                _recoveryStart = RecoveryStart.AwaitingProfile;

                return;
            }

            await _session.OfferRecordingRecoveryAsync( );
            if ( _host.Quitting || _recoveryClosed )
            {
                return;
            }

            var ready = await ReadStartupRecoveryAsync( );
            if ( _host.Quitting || _recoveryClosed )
            {
                await ReleaseUnadoptedRecoveryAsync( ready );

                return;
            }

            keepCurrentDrawing |= OperatingSystem.IsWindows( ) && HasWorkDuringRecoveryWait;
            showInk = await AdoptRecoveryAsync( ready, keepCurrentDrawing );
        }
        catch ( WindowsPreviewRecoveryBusyException error )
        {
            _recoveryStart = RecoveryStart.AwaitingLease;
            Status = Text.WillRetry( Describe( error ) );
            ScheduleRecoveryLeaseRetry( );
        }
        catch ( Exception error ) when ( PreviewFileIO.IsFileActionError( error ) )
        {
            ReportRecoveryUnavailable( error );
        }
        finally
        {
            FinishRecoveryStartup( keepCurrentDrawing );
        }

        if ( showInk && _revealRecoveredInk && _lifecycle.IsCurrent( revealEpoch ) )
        {
            _host.ShowRecoveredInk( );
        }
    }

    private async Task<bool> ResolveWindowsDefaultAsync( )
    {
        if ( !_host.HasProfile || !_session.Preferences.DefaultSessionConfigReadable )
        {
            Status = Text.WaitingForSettings;

            return false;
        }

        var files = _host.SessionFiles;
        if ( files.ResolvedDefaultPath is not null )
        {
            return true;
        }

        try
        {
            var configured = _session.Preferences.Authored.Session.Path;
            var path = await Task.Run( ( ) => WindowsSessionPath.Resolve( files.Paths, configured ) );
            files.SetDefaultPath( path );
            return true;
        }
        catch ( Exception error ) when ( PreviewFileIO.IsFileActionError( error ) )
        {
            Status = Text.DefaultSessionUnavailable( Describe( error ) );
            if ( error is IOException or UnauthorizedAccessException )
            {
                _host.RequestProfileReload( TimeSpan.FromSeconds( ProfileReloadTiming.WindowsRetrySeconds ) );
            }

            return false;
        }
    }

    /// <summary>Runs on the UI thread before each attempt to open the recovery store, so tests can observe or hold an attempt.</summary>
    internal Func<Task>? OpeningStore { get; set; }

    /// <summary>Runs on the worker with the recovery lease held, before the worker opens the default session or reads recovery.</summary>
    internal Func<Task>? StoreOpened { get; set; }

    private async Task<StartupRecovery> ReadStartupRecoveryAsync( )
    {
        if ( OpeningStore is { } opening )
        {
            await opening( );
        }

        var root = _host.StateDirectory;
        var policy = RecoveryHistoryPolicy;
        var defaultPath = OperatingSystem.IsWindows( ) ? _host.SessionFiles.DefaultPath : null;
        var failures = Failures;
        var storeOpened = StoreOpened;

        return await Task
            .Run( ( ) => OpenRecoveryAsync( root, policy, defaultPath, failures, storeOpened ) )
            .ConfigureAwait( false );
    }

    private async Task<bool> AdoptRecoveryAsync( StartupRecovery ready, bool keepCurrentDrawing )
    {
        _store = ready.Store;
        if ( ready.DefaultOwnership is { } ownership )
        {
            _host.SessionFiles.AdoptDefaultOwnership( ownership );
        }

        var snapshot = ready.Load.Snapshot;
        _recoveryRevision = snapshot?.Revision ?? 0;
        var restore = !keepCurrentDrawing && _session.Controller.State.Config.Session.RestoreOnStart;
        var windows = OperatingSystem.IsWindows( );
        var mismatchedDefault = windows && snapshot is not null && IsMismatchedDefault( snapshot );
        var discardedDefault = !windows && SuppressesSavedDefault( snapshot );
        var showInk = RestoreCheckpoint( ready.Store, snapshot, restore && !mismatchedDefault );

        if ( discardedDefault )
        {
            // Keep suppressing the stale autosave when a clean quit checkpoints the same untitled drawing again.
            _discardedDefaultDrawing = _session.Snapshot;
        }

        if ( restore && discardedDefault )
        {
            // Adopt the saved revision so the next autosave can replace the discarded file.
            await OpenStartupSessionAsync( _host.SessionFiles.DefaultPath, restoreDrawing: false );
        }
        else if ( restore )
        {
            await RestoreSavedSessionAsync( mismatchedDefault ? null : snapshot );
        }

        if ( mismatchedDefault && snapshot is { HasChanges: true } && !_host.Quitting )
        {
            await OfferMismatchedRecoveryAsync( ready.Store );
        }

        if ( !_host.Quitting )
        {
            _host.SessionFiles.CompleteDefaultRecovery( );
            await ConfigureStartupSessionsAsync( ready.Load.Warning );
        }

        return showInk;
    }

    private void ReportRecoveryUnavailable( Exception error )
    {
        Status = Text.Unavailable( Describe( error ) );
        Failures.Report( PreviewFailureNames.RecoveryStart, error );
    }

    private void FinishRecoveryStartup( bool keepCurrentDrawing )
    {
        if ( OperatingSystem.IsWindows( ) && !keepCurrentDrawing && _recoveryStart == RecoveryStart.Restoring )
        {
            _windowsStartupDrawing = _session.Snapshot;
            _windowsStartupPath = _host.DrawingPath;
        }

        if ( _recoveryStart == RecoveryStart.Restoring )
        {
            _recoveryStart = RecoveryStart.Finished;
        }

        _host.EndBusy( );
        if ( !_host.Quitting )
        {
            _host.UpdateDrawingStatus( );
            if ( keepCurrentDrawing )
            {
                Schedule( );
            }
        }
    }

    private bool RestoreCheckpoint( PreviewRecoveryStore store, PreviewRecoverySnapshot? snapshot, bool restore )
    {
        if ( snapshot is null || !restore )
        {
            if ( OperatingSystem.IsWindows( ) && snapshot is { HasChanges: true } )
            {
                store.DeferCheckpoint( snapshot );
                _startedWithDeferredCheckpoint = true;
                Status = Text.EarlierWillBeArchived;
            }
            else
            {
                Status = Text.Ready;
            }

            return false;
        }

        var windows = OperatingSystem.IsWindows( );
        if ( windows && snapshot is { HasChanges: false, IsDefault: true, Discarded: false } )
        {
            Status = Text.Ready;
            return false;
        }

        _host.DrawingPath = IsDefaultCheckpoint( snapshot ) ? null : snapshot.FilePath;
        var source = windows ? _host.DrawingPath : RecoveredNamedPath( );
        if ( windows || source is not null || snapshot.Retained is not null )
        {
            _host.SessionFiles.RestoreAssets( snapshot.Retained, snapshot.Drawing, source );
        }

        _session.Restore( WithRestoreTools( snapshot.Drawing ), snapshot.HasChanges );

        if ( OperatingSystem.IsWindows( ) && snapshot.HasChanges )
        {
            _restoredDirtyCheckpoint = true;
            _host.MarkSessionAutosaved( );
        }

        if ( !windows && SuppressesSavedDefault( snapshot ) )
        {
            Status = Text.Ready;

            return false;
        }

        Status = snapshot.HasChanges ? Text.Recovered : Text.ReopenedDrawing;

        return snapshot.HasChanges && !_session.Controller.State.Scene.Shapes.IsEmpty;
    }

    // Keep even a clean checkpoint on its named source until opening it supplies a verified revision.
    // Home can leave the default path on a checkpoint without an explicit default marker.
    private string? RecoveredNamedPath( )
    {
        if ( _host.DrawingPath is not { } path || _host.SessionFiles.IsDefault( path ) )
        {
            return null;
        }

        return path;
    }

    /// <summary>Whether the checkpoint was recorded for the default session.</summary>
    private static bool IsDefaultCheckpoint( PreviewRecoverySnapshot snapshot ) => snapshot.IsDefault is true;

    private bool IsMismatchedDefault( PreviewRecoverySnapshot snapshot ) =>
        IsDefaultCheckpoint( snapshot ) && !_host.SessionFiles.IsDefault( snapshot.FilePath );

    private static bool SuppressesSavedDefault( PreviewRecoverySnapshot? snapshot ) =>
        snapshot is { HasChanges: false, IsDefault: true, Discarded: true };

    private async Task OfferMismatchedRecoveryAsync( PreviewRecoveryStore store )
    {
        try
        {
            var archived = await store.ArchiveDeferredCheckpointAsync( );
            if ( archived is not null && !_host.Quitting )
            {
                _reportedArchivedCheckpoint = true;
                var name = Path.GetFileName( archived.Path );
                Status = Text.EarlierInRecent( Status, name );
            }
        }
        catch ( Exception error ) when ( PreviewFileIO.IsFileActionError( error ) )
        {
            Status = Text.EarlierKept( Status, Describe( error ) );
            Failures.Report( PreviewFailureNames.RecoveryArchive, error );
        }
    }

    private async Task ConfigureStartupSessionsAsync( string? warning )
    {
        var paths = _host.SessionFiles.Paths;
        var sessionPath = _host.SessionFiles.ActivePath;
        var sourceDirectory = Path.GetDirectoryName( _host.DrawingPath ?? sessionPath )!;
        var defaultDirectory = Path.GetDirectoryName( _host.SessionFiles.DefaultPath )!;
        var found = await Task.Run( ( ) =>
        {
            var catalogue = new SessionCatalogue( paths.Catalogue );
            var notices = FindRecoveryNotices( catalogue, paths.StateDirectory, paths.SessionsDirectory, sourceDirectory, defaultDirectory );

            return (Notices: notices, Recent: PreviewSessionFiles.Recent( catalogue ), Copies: SessionStore.InspectDamagedCopies( sessionPath ));
        } );
        if ( _host.Quitting )
        {
            return;
        }

        _recoveryNotices = found.Notices;
        _session.ShowRecoveryNotices( _recoveryNotices.Length );
        var windows = OperatingSystem.IsWindows( );
        var name = Path.GetFileNameWithoutExtension( windows ? sessionPath : _host.DrawingPath ) ?? Text.UntitledSession;
        _session.Controller.ConfigureSessions( new( name,
            Recent: found.Recent, FileOperationsAvailable: true, AtHome: windows ? _host.SessionFiles.AtDefault : _host.DrawingPath is null )
        { DamagedCopies = found.Copies } );

        if ( warning is not null )
        {
            Status += " " + warning;
        }
    }

    private async Task RestoreSavedSessionAsync( PreviewRecoverySnapshot? recovery )
    {
        if ( recovery is { HasChanges: true } || SuppressesSavedDefault( recovery ) )
        {
            return;
        }

        var path = recovery?.FilePath ?? _host.SessionFiles.DefaultPath;

        await OpenStartupSessionAsync( path, restoreDrawing: true );
    }

    private async Task OpenStartupSessionAsync( string path, bool restoreDrawing )
    {
        var files = _host.SessionFiles;
        using var captured = files.Capture( _session.Snapshot );
        var policy = SessionStorePolicy.From( _session.Controller.State.Config );
        var work = files.Prepare( captured, SessionFileAction.Open, path, null, policy, CancellationToken.None, startup: true );

        using var delivery = await Task.Run( work );
        if ( _host.Quitting || !delivery.Result.Success || delivery.Result.Active is not { } active )
        {
            if ( !_host.Quitting && delivery.Result.LoadError is not (null or LoadError.NotFound) )
            {
                _host.ReportUnopenedSession( path, delivery.Result );
            }

            return;
        }

        _host.AdoptStartupDelivery( delivery );
        if ( !restoreDrawing )
        {
            return;
        }

        var drawing = OperatingSystem.IsWindows( ) ? policy.LimitHistory( active.Value.Session ) : active.Value.Session;
        _session.Restore( WithRestoreTools( drawing ) );
        _host.DrawingPath = files.IsDefault( active.Path ) ? null : active.Path;
        _host.RefreshBackupCondition( );
        Status = Text.ReopenedSession;
    }

    private static async Task<StartupRecovery> OpenRecoveryAsync( string root, SessionStorePolicy? historyPolicy, string? defaultPath,
        PreviewFailures failures, Func<Task>? storeOpened )
    {
        var store = PreviewRecoveryStore.Open( root, failures: failures );
        IDisposable? defaultOwnership = null;

        try
        {
            if ( storeOpened is not null )
            {
                await storeOpened( )
                    .ConfigureAwait( false );
            }

            if ( defaultPath is not null )
            {
                defaultOwnership = AcquireDefaultOwnership( defaultPath );
            }

            return new( store, store.Load( historyPolicy ), defaultOwnership );
        }
        catch
        {
            defaultOwnership?.Dispose( );
            await CloseWithDiagnosticsAsync( store, failures )
                .ConfigureAwait( false );

            throw;
        }
    }

    private async Task ReleaseUnadoptedRecoveryAsync( StartupRecovery ready )
    {
        try
        {
            await CloseWithDiagnosticsAsync( ready.Store, Failures );
        }
        finally
        {
            ready.DefaultOwnership?.Dispose( );
        }
    }

    private static IDisposable AcquireDefaultOwnership( string path )
    {
        try
        {
            WindowsSessionPath.RequireAvailable( path, checkLiveLease: false );
        }
        catch ( Exception error ) when ( PreviewFileIO.IsFileActionError( error ) )
        {
            throw new WindowsPreviewRecoveryBusyException( text => text.HostRecovery.DefaultSessionUnusable( PreviewFileIO.Describe( error, text ) ), error );
        }

        return SessionStore.TryAcquireOwnership( path ) ??
            throw new WindowsPreviewRecoveryBusyException( static text => text.HostRecovery.DefaultSessionOwned );
    }

    private sealed record StartupRecovery( PreviewRecoveryStore Store, PreviewRecoveryLoad Load, IDisposable? DefaultOwnership );
}
