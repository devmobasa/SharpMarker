using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Interaction;
using SharpMarker.Services.Images;
using SharpMarker.Services.Persistence;

namespace SharpMarker.DesktopPreview;

internal sealed partial class PreviewSessionFiles
{
    internal string? ClearRefusal( string? requestedPath, string? displayedPath )
    {
        if ( !SessionStore.PathComparer.Equals( requestedPath, ActivePath ) )
        {
            return "The active file changed while saving. Choose Clear again to clear the new file.";
        }

        if ( !SessionStore.PathComparer.Equals( displayedPath ?? DefaultPath, ActivePath ) )
        {
            return "The active file does not match the displayed drawing. Reopen the drawing you want to clear.";
        }

        if ( IsRecoveredNamed )
        {
            return "To clear the saved drawing, reopen it first. Your recovered changes are still available.";
        }

        return null;
    }

    private static SessionOperationResult RunAdditionalAction( SessionOperations operations, SessionStore? source, StoredSession snapshot,
        SessionFileAction action, string destination, Session? initial, CancellationToken stop, Size2? canvas,
        IReadOnlyDictionary<AssetId, byte[]> pending )
    {
        if ( action == SessionFileAction.Info )
        {
            return new( null );
        }

        if ( action == SessionFileAction.Home )
        {
            var opened = operations.Open( destination );
            if ( opened.LoadError == LoadError.NotFound )
            {
                return operations.Create( destination, initial: initial );
            }

            return opened;
        }

        if ( action == SessionFileAction.Sanitized )
        {
            var size = canvas ?? new Size2( PreviewSizes.Width, PreviewSizes.Height );
            using var assets = new PreviewAssetSnapshot( snapshot.Retain( ), pending.ToImmutableDictionary( ) );
            var copy = SanitizedCopyService.Prepare( snapshot.Session, size, id => assets.Read( id, stop ), stop );
            stop.ThrowIfCancellationRequested( );

            return operations.Create( destination, initial: copy.Session, newAssets: copy.Assets );
        }

        if ( source is null )
        {
            throw new InvalidOperationException( "This operation requires the active drawing file." );
        }

        var saved = operations.SaveOrConflict( source, snapshot, pending );
        if ( !saved.Success || saved.ConflictCopy )
        {
            return saved with { Error = saved.Error ?? SessionOperationError.SourceChanged };
        }

        var active = saved.Active!;
        if ( action == SessionFileAction.Rename )
        {
            var renamed = operations.Rename( source, active.Value, destination );
            if ( renamed.Success )
            {
                active.Value.Dispose( );

                return renamed;
            }

            renamed.Active?.Value.Dispose( );

            return renamed with { Active = active };
        }

        return ClearSavedSession( operations, source, active, initial );
    }

    private static SessionOperationResult ClearSavedSession( SessionOperations operations, SessionStore source, ActiveSession active, Session? initial )
    {
        var cleared = SessionClearing.Clear( source, active.Value, operations, preserveOriginal: true );
        if ( !cleared.Cleared )
        {
            cleared.Result.Active?.Value.Dispose( );

            return new( active, cleared.Result.Error ?? SessionOperationError.Io );
        }

        var fresh = operations.Create( active.Path, active.Value.Session.Info.Id, initial );
        if ( fresh.Success )
        {
            cleared.Result.Active?.Value.Dispose( );
            active.Value.Dispose( );

            return fresh with { Created = false };
        }

        operations.DiscardFailedCreate( fresh );
        fresh.Active?.Value.Dispose( );
        using var recovery = new SessionStore( cleared.RecoveryPath );
        var restored = operations.RestoreMove( recovery, cleared, active );
        active.Value.Dispose( );
        if ( restored.Success )
        {
            cleared.Result.Active?.Value.Dispose( );

            return restored with { Error = fresh.Error ?? SessionOperationError.SaveFailed };
        }

        restored.Active?.Value.Dispose( );

        return cleared.Result with { Error = fresh.Error ?? SessionOperationError.SaveFailed };
    }

    private static SessionFileSummary InspectSession( string path )
    {
        using var store = new SessionStore( path );
        using var inspection = store.InspectSaved( );
        var summary = new SessionFileSummary( Path.GetFileNameWithoutExtension( path ), inspection.PrimaryBytes, inspection.BackupBytes )
        {
            State = FileState( inspection.State ),
            RootMissing = inspection.Primary.Error == LoadError.NotFound,
            Reason = inspection.Error?.ToString( ) ?? "",
            ImageBytes = inspection.ImageBytes,
            MissingImages = inspection.MissingImages
        };

        if ( inspection.Summary is not { } stored )
        {
            return summary;
        }

        var document = stored.Session.Document;

        return summary with
        {
            Boards = document.Boards.Length,
            Pages = document.Scenes.Length,
            Shapes = document.Scenes.Sum( page => page.Shapes.Length ),
            History = stored.Session.Histories.Values.Any( history => !history.Undo.IsEmpty || !history.Redo.IsEmpty ),
            SavedAtUtc = stored.SavedAtUtc
        };
    }

    private static SavedFileState FileState( SavedSessionState state ) => state switch
    {
        SavedSessionState.Saved => SavedFileState.Saved,
        SavedSessionState.BackupOnly => SavedFileState.BackupOnly,
        SavedSessionState.Unreadable => SavedFileState.Unreadable,
        _ => SavedFileState.NoFile
    };
}
