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

    internal void PrepareAdoption( string path, SessionOwnership? ownership )
    {
        if ( _disposed )
        {
            ownership?.Dispose( );

            return;
        }

        var canonical = SessionStore.ResolvePath( path );
        if ( _persistence is null )
        {
            ReplacePersistence( canonical, _session.Snapshot, ownership );

            return;
        }

        var resolvedOwnership = ownership ?? _host.CurrentSessionFiles?.DefaultOwnershipFor( canonical );
        _persistence.PrepareAdoption( canonical, resolvedOwnership );
    }

    internal void Adopt( ActiveSession active, DamagedSessionCopies? damagedCopies, bool replacesDrawing, SessionOwnership? ownership = null )
    {
        if ( _disposed )
        {
            ownership?.Dispose( );

            return;
        }

        var canonical = SessionStore.ResolvePath( active.Path );
        if ( _persistence is null )
        {
            ReplacePersistence( canonical, active.Value.Session, ownership );
        }
        else if ( ownership is not null || !OwnsPath( canonical ) )
        {
            PrepareAdoption( canonical, ownership );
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
}
