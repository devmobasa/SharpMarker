using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Interaction.Operations;
using SharpMarker.Services.Persistence;

namespace SharpMarker.App;

internal sealed partial class SessionPersistence
{
    internal WorkerNotice? StorageWarning => SessionStorageNotices.Storage( _stored );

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
            return new SessionSaveFailedNotice( SessionErrorNotices.Save( save ) );
        }

        if ( result.Error is { } operation )
        {
            return new SessionSaveFailedNotice( SessionErrorNotices.Operation( operation ) );
        }

        return new SessionSaveFailedNotice( null );
    }
}
