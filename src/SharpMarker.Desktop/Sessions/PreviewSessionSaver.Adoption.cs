using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Hosting;
using SharpMarker.Interaction;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Desktop;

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
                ReplacePersistence( canonical, active.Value.Session, ownership: null );
            }

            if ( resolvedOwnership is not null || !OwnsPath( canonical ) )
            {
                _persistence!.PrepareAdoption( canonical, resolvedOwnership );
                resolvedOwnership = null;
            }

            if ( replacesDrawing )
            {
                _generation++;
                _running = null;
                _queued = null;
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
        if ( _disposed || _persistence is not { } persistence || _host.CurrentSessionFiles is { IsRecoveredNamed: true } )
        {
            return;
        }

        if ( !_session.Controller.State.Config.Session.Save )
        {
            Drain( );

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
            new( name, savedAtUtc, assetBytes, _recent, FileOperationsAvailable: true, AtHome: files.AtDefault )
            {
                DamagedCopies = damagedCopies
            } );
    }

    private void ReplacePersistence( string canonicalPath, Session baseline, SessionOwnership? ownership )
    {
        var catalogue = new SessionCatalogue( _host.SessionFiles.Paths.Catalogue );
        var quiet = _host.CurrentSessionFiles is { } files &&
            files.ResolvedDefaultPath is { } defaultPath &&
            SessionStore.PathComparer.Equals( canonicalPath, defaultPath );

        var next = new SessionPersistence( canonicalPath, _time, Post, catalogue: quiet ? null : catalogue,
            recoveryDirectory: _host.StateDirectory )
        {
            Recent = catalogue
        };

        if ( ownership is not null )
        {
            next.PrepareAdoption( canonicalPath, ownership );
            var folder = Path.GetFileNameWithoutExtension( canonicalPath ) + StorageNames.Assets;
            next.Adopt( new( canonicalPath, new( baseline, 0, folder, DateTimeOffset.MinValue ) ) );
        }
        else
        {
            next.Start( baseline );
        }

        _persistence?.Dispose( );
        _persistence = next;
        _syncedAssets = ImmutableDictionary<AssetId, byte[]>.Empty;
        _generation++;
        _running = null;
        _queued = null;
        SyncSettings( );
    }

    private sealed record UnopenedSessionNotice( string File, SessionFailureReason Reason ) : WorkerNotice
    {
        public override string Format( UiText text ) =>
            text.Decisions.NamedProblem( File, text.Decisions.SessionUnopened( Reason.Name ) );
    }
}
