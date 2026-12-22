using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Interaction.Operations;
using SharpMarker.Services.Persistence;

namespace SharpMarker.App;

internal sealed partial class SessionPersistence
{
    internal WorkerNotice? StorageWarning => SessionStorageNotices.Storage( _stored );

    /// <summary>Why the session in use came from its backup; none for one read from its own file, or saved since.</summary>
    internal OpenedBackup? OpenedBackup => _stored?.OpenedBackup;

    internal ImmutableArray<HistoryWarning> LostUndo => _stored?.LostUndo ?? [];

    internal ImmutableArray<AssetId> MissingImages
    {
        get
        {
            if ( _stored is not { } stored )
            {
                return [];
            }

            return [.. stored.MissingAssets];
        }
    }

    private static WorkerNotice SaveFailure( SessionOperationResult result )
    {
        if ( result.Error == SessionOperationError.SavedNotFlushed )
        {
            return new FixedWorkerNotice( WorkerNoticeId.SessionDurabilityWarning );
        }

        if ( result.SaveError is { } save )
        {
            return new SessionSaveFailedNotice( SessionErrorNotices.Save( save, result.Failure ) );
        }

        if ( result.Error is { } operation )
        {
            return new SessionSaveFailedNotice( SessionErrorNotices.Operation( operation, result.Failure ) );
        }

        return new SessionSaveFailedNotice( null );
    }
}
