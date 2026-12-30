using System.Collections.Immutable;
using Avalonia.Threading;
using Wayscriber.Config;
using Wayscriber.Config.Storage;
using Wayscriber.Domain;
using Wayscriber.Hosting;
using Wayscriber.Interaction;
using Wayscriber.Services.Persistence;

namespace Wayscriber.Desktop;

internal sealed partial class PreviewSessionSaver
{
    internal async Task<bool> SaveViaFilesAsync( Session snapshot, string? chosenPath, bool saveAs, bool explicitFile,
        Func<bool> isCurrentDrawing )
    {
        var files = _host.SessionFiles;
        var drawingId = _session.Snapshot.Info.Id;
        using var retained = Capture( snapshot );
        var policy = SessionStorePolicy.From( _session.Controller.State.Config );
        var work = files.Prepare( retained, null, chosenPath, null, policy, CancellationToken.None, saveAs: saveAs,
            sourceOwned: OwnsPath( files.ActivePath ) );

        using var delivery = await Task.Run( work );
        if ( !isCurrentDrawing( ) )
        {
            return false;
        }

        delivery.RequirePublished( );
        AdoptDelivery( delivery, replacesDrawing: false );
        _session.ImagesPersisted( delivery.Result.Active!.Value );
        _host.OnSaveAccepted( snapshot, delivery.Result, delivery.Recent, delivery.DamagedCopies,
            explicitFile, drawingId, delivery.Result.Active!.Value.Session.Info );

        return delivery.Result.Success;
    }

    internal void AdoptDelivery( PreviewSessionFileDelivery delivery, bool replacesDrawing )
    {
        if ( delivery.Result.Active is not { } active )
        {
            return;
        }

        var ownership = delivery.TakeOwnership( active.Path );
        _host.SessionFiles.SyncActive( active, replacesDrawing );
        Adopt( active, delivery.DamagedCopies, replacesDrawing, ownership );
    }

    internal void Adopt( ActiveSession active, DamagedSessionCopies? damagedCopies, bool replacesDrawing, SessionOwnership? ownership = null )
    {
        if ( _disposed )
        {
            ownership?.Dispose( );

            return;
        }

        var canonical = SessionStore.ResolvePath( active.Path );
        var resolvedOwnership = ownership ?? _host.CurrentSessionFiles?.DefaultOwnershipFor( canonical );
        try
        {
            if ( _persistence is null )
            {
                ReplacePersistence( canonical, active.Value.Session, ownership: null, seedFromFiles: false );
            }

            if ( resolvedOwnership is not null || !OwnsPath( canonical ) )
            {
                _persistence!.PrepareAdoption( canonical, resolvedOwnership );
                resolvedOwnership = null;
            }

            if ( replacesDrawing )
            {
                _generation++;
                AbandonQueuedReport( );
                _running = null;
                _queued = null;
                _cleanSnapshot = null;
            }

            _persistence!.Adopt( new( canonical, active.Value ), damagedCopies );
            _syncedAssets = ImmutableDictionary<AssetId, byte[]>.Empty;
            SyncSettings( );
        }
        catch
        {
            resolvedOwnership?.Dispose( );
            _persistence?.CancelAdoption( );

            throw;
        }
    }

    internal void RefreshBackupCondition( )
    {
        if ( _persistence is not { OpenedBackup: { } backup, SavedAtUtc: { } savedAt } persistence )
        {
            _session.Controller.RemoveDecision( DecisionKind.SessionBackup );

            return;
        }

        var notice = new OpenedBackupNotice( Path.GetFileName( persistence.ActivePath ), savedAt,
            backup.RootError == LoadError.NotFound, Path.GetFileName( backup.DamagedCopy ), !persistence.LostUndo.IsEmpty );

        _session.Controller.ShowDecision( new( DecisionKind.SessionBackup, notice.ToString( ), notice, DecisionResolution.Sessions ) );
    }

    internal bool StartsNew => _persistence?.StartsNew == true;

    internal void StartNewSession( string homePath )
    {
        if ( _disposed || !_host.ProfileAvailable )
        {
            return;
        }

        var files = _host.SessionFiles;
        var directory = NativeFiles.ResolvePath( files.Paths.SessionsDirectory );
        var suffix = $" {SessionNames.Dated( _time.GetLocalNow( ) )}";
        var path = SessionNames.FreePath( directory, Path.GetFileNameWithoutExtension( homePath ), suffix );
        files.StartNew( path );
        var baseline = _session.HasChanges ? Session.Create( ) : _session.Snapshot;
        ReplacePersistence( path, baseline, ownership: null, seedFromFiles: false );
        _persistence!.StartNew( path );
        _persistence.Start( baseline );
    }

    internal void ShowUnopenedSession( string path, SessionOperationResult result )
    {
        var notice = new UnopenedSessionNotice( Path.GetFileName( path ), SessionFailureReason.Of( result ) );
        _session.Controller.ShowDecision( new( DecisionKind.SessionUnopened, path, notice, DecisionResolution.Sessions ) );
    }

    internal void ClearUnopenedSession( ) => _session.Controller.RemoveDecision( DecisionKind.SessionUnopened );

    internal void Drain( )
    {
        while ( _completions.TryDequeue( out var result ) )
        {
            HandleResult( result );
        }
    }

    /// <summary>
    /// Drains any in-flight save or starts a final save within <paramref name="timeout"/>.
    /// <see cref="SessionPersistence.Finish"/> reserves up to half of that budget (capped at 10 s) for writing a recovery copy when the
    /// primary save does not land, so inside the host's 2-second drain budget up to 1 s goes to the primary save and up to 1 s to recovery.
    /// </summary>
    internal void FinishForShutdown( Session snapshot, TimeSpan timeout )
    {
        StopTimer( );
        if ( _disposed )
        {
            return;
        }

        if ( !_session.Controller.State.Config.Session.Save )
        {
            Drain( );

            return;
        }

        if ( _persistence is null && _host.ProfileAvailable && _session.HasChanges )
        {
            var files = _host.CurrentSessionFiles;
            if ( files is { ResolvedDefaultPath: not null } && (!OperatingSystem.IsWindows( ) || files.DefaultReady) )
            {
                EnsurePersistenceForSave( files );
            }
            else
            {
                WriteUnownedRecoveryCopy( snapshot );

                return;
            }
        }

        if ( _persistence is not { } persistence )
        {
            return;
        }

        try
        {
            SyncSettings( );
            SyncPendingAssets( persistence );
            persistence.Observe( snapshot, _session.Controller.MissingImages );
            persistence.Finish( snapshot, Drain, timeout );
        }
        catch ( Exception error ) when ( error is SessionRecoveryException || PreviewFileIO.IsFileActionError( error ) )
        {
            _session.Links.Failures.Report( PreviewFailureNames.FileAction, error );
        }
    }

    private void WriteUnownedRecoveryCopy( Session snapshot )
    {
        try
        {
            FileOperations.Durable.CreatePrivateDirectory( _host.StateDirectory );
            var defaultPath = _host.CurrentSessionFiles?.ResolvedDefaultPath ?? AppPaths.ForProfile( _host.StateDirectory ).DefaultSession;
            var recoveryName = Path.GetFileName( SessionClearing.RecoveryPath( defaultPath ) );
            var destination = Path.Combine( _host.StateDirectory, recoveryName );
            var policy = SessionStorePolicy.From( _session.Controller.State.Config ) with { MaximumFileBytes = StorageLimits.SessionRootBytes };
            using var captured = new StoredSession( snapshot, 0, Path.GetFileNameWithoutExtension( defaultPath ) + StorageNames.Assets,
                DateTimeOffset.MinValue );

            var saved = SaveUnownedRecovery( captured, destination, policy );
            if ( !saved.Success && saved.SaveError is SaveError.TooLarge or SaveError.FileSizeCap && policy.PersistHistory )
            {
                saved.Active?.Value.Dispose( );
                saved = SaveUnownedRecovery( captured, destination, policy with { PersistHistory = false } );
            }

            using var active = saved.Active?.Value;
            if ( !saved.Success )
            {
                var error = saved.Failure?.Exception ?? new IOException( saved.SaveError?.ToString( ) ?? saved.Error?.ToString( ) );
                _session.Links.Failures.Report( PreviewFailureNames.FileAction, error );
            }
        }
        catch ( Exception error ) when ( PreviewFileIO.IsFileActionError( error ) )
        {
            _session.Links.Failures.Report( PreviewFailureNames.FileAction, error );
        }
    }

    private SessionOperationResult SaveUnownedRecovery( StoredSession captured, string destination, SessionStorePolicy policy ) =>
        new SessionOperations( files: Files, time: _time, policy: policy )
            .SaveRecovery( captured, destination, _session.ImageAssets );

    internal void WaitForShutdown( )
    {
        StopTimer( );
        _persistence?.Wait( );
        Drain( );
    }

    internal void ConfigureSessionPanel( string? drawingPath, DateTimeOffset? savedAtUtc, long? assetBytes,
        ImmutableArray<RecentSessionItem> recent, DamagedSessionCopies damagedCopies )
    {
        if ( !recent.IsDefault )
        {
            _recent = recent;
        }

        var files = _host.SessionFiles;
        var name = Path.GetFileNameWithoutExtension( drawingPath ?? files.ActivePath );
        _session.Controller.ConfigureSessions(
            new( name, savedAtUtc, assetBytes, _recent, FileOperationsAvailable: true, AtHome: files.AtDefault && !StartsNew )
            {
                DamagedCopies = damagedCopies
            } );
    }

    private bool TryPrepareForObserve( )
    {
        if ( !_host.CanAutosave || !_host.ProfileAvailable )
        {
            return false;
        }

        var files = _host.CurrentSessionFiles ?? _host.SessionFiles;
        if ( files.ResolvedDefaultPath is null && _persistence is null )
        {
            return false;
        }

        EnsurePersistenceForSave( files );

        return _persistence is not null;
    }

    private void ScheduleFromPersistence( SessionPersistence persistence )
    {
        if ( persistence.NextDelay( gesture: false ) is not { } delay )
        {
            _wasBlocked = false;
            StopTimer( );

            return;
        }

        var blocked = _host.AutosaveBlocked;
        _wasBlocked = blocked;
        if ( _timer is null || !blocked )
        {
            StopTimer( );
            ArmTimer( delay > TimeSpan.Zero ? delay : BlockedRetry );
        }
    }

    private void ArmTimer( TimeSpan delay )
    {
        var epoch = _timerEpoch;
        var due = delay > MinimumDelay ? delay : MinimumDelay;
        _timer = _time.CreateTimer( _ => Dispatcher.UIThread.Post( ( ) =>
        {
            if ( !_disposed && epoch == _timerEpoch )
            {
                Check( );
            }
        } ), null, due, Timeout.InfiniteTimeSpan );
    }

    private void SyncPendingAssets( SessionPersistence persistence )
    {
        var current = _session.ImageAssets;
        if ( ReferenceEquals( current, _syncedAssets ) )
        {
            return;
        }

        foreach ( var (id, bytes) in current )
        {
            if ( !persistence.PendingAssets.ContainsKey( id ) )
            {
                persistence.InstallAsset( id, bytes );
            }
        }

        _syncedAssets = current;
    }

    private void EnsurePersistenceForSave( PreviewSessionFiles files )
    {
        var activePath = SessionStore.ResolvePath( files.ActivePath );
        if ( _persistence is null )
        {
            var baseline = _session.HasChanges ? Session.Create( ) : _session.Snapshot;
            ReplacePersistence( activePath, baseline, files.DefaultOwnershipFor( activePath ) );

            return;
        }

        if ( _persistence.OwnedPath is null && files.OwnsDefault( activePath ) && SessionStore.PathComparer.Equals( _persistence.ActivePath, activePath ) )
        {
            _persistence.PrepareAdoption( activePath, files.DefaultOwnershipFor( activePath ) );
        }
    }

    private async Task<SaveOutcome> WaitForExplicitAsync( Task<WorkerNotice?> report )
    {
        var notice = await report;
        if ( notice is null )
        {
            return new( Saved: true, Failure: null );
        }

        return new( Saved: false, Failure: notice.Format( _session.Controller.UiText ) );
    }

    private async Task<SaveOutcome> WaitForActiveSaveAsync( )
    {
        if ( _activeSave is { } active )
        {
            await active.Task;
        }

        var saved = _persistence is not { SaveFailed: true };

        return new( saved, Failure: null );
    }

    private void AbandonQueuedReport( )
    {
        var abandoned = _queuedReport;
        _queuedReport = null;
        abandoned?.TrySetResult( new SessionSaveFailedNotice( null ) );
    }

    private void DrainAndDisposeQueue( )
    {
        while ( _completions.TryDequeue( out var stale ) )
        {
            stale.Dispose( );
        }
    }

    private void ReplacePersistence( string canonicalPath, Session baseline, SessionOwnership? ownership, bool seedFromFiles = true )
    {
        var catalogue = new SessionCatalogue( _host.SessionFiles.Paths.Catalogue, Files );
        var quiet = _host.CurrentSessionFiles is { } files &&
            files.ResolvedDefaultPath is { } defaultPath &&
            SessionStore.PathComparer.Equals( canonicalPath, defaultPath );

        var next = new SessionPersistence( canonicalPath, _time, Post, catalogue: quiet ? null : catalogue,
            recoveryDirectory: _host.StateDirectory )
        {
            Files = Files,
            Recent = catalogue
        };

        if ( ownership is not null )
        {
            using var captured = CaptureSeed( canonicalPath, baseline, seedFromFiles );
            next.PrepareAdoption( canonicalPath, ownership );
            next.Adopt( new( canonicalPath, captured ) );
        }
        else
        {
            next.Start( baseline );
            if ( seedFromFiles )
            {
                using var captured = _host.SessionFiles.CaptureFor( canonicalPath, baseline );
                InstallRecoveredAssets( next, captured );
            }
        }

        _persistence?.Dispose( );
        _persistence = next;
        _syncedAssets = ImmutableDictionary<AssetId, byte[]>.Empty;
        _generation++;
        AbandonQueuedReport( );
        _running = null;
        _queued = null;
        _cleanSnapshot = null;
        SyncSettings( );
    }

    private StoredSession CaptureSeed( string canonicalPath, Session baseline, bool seedFromFiles )
    {
        if ( seedFromFiles )
        {
            return _host.SessionFiles.CaptureFor( canonicalPath, baseline );
        }

        return new( baseline, 0, Path.GetFileNameWithoutExtension( canonicalPath ) + StorageNames.Assets, DateTimeOffset.MinValue );
    }

    private static void InstallRecoveredAssets( SessionPersistence persistence, StoredSession captured )
    {
        if ( captured.RetainedAssets.IsEmpty )
        {
            return;
        }

        foreach ( var (id, asset) in captured.RetainedAssets )
        {
            using var buffer = new MemoryStream( );
            asset.CopyTo( buffer );
            persistence.InstallAsset( id, buffer.ToArray( ) );
        }
    }

    private sealed record UnopenedSessionNotice( string File, SessionFailureReason Reason ) : WorkerNotice
    {
        public override string Format( UiText text ) =>
            text.Decisions.NamedProblem( File, text.Decisions.SessionUnopened( Reason.Name ) );
    }
}
