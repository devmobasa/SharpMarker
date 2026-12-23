using SharpMarker.Interaction.Operations;

namespace SharpMarker.Services.Persistence;

/// <summary>Keeps the outcome of a session operation typed until the display owner formats it.</summary>
public static class SessionErrorNotices
{
    /// <summary>The same cleanup outcome in every host; a failed or unconfirmed deletion never claims the files are gone.</summary>
    public static WorkerNotice DamagedCopyCleanup( SessionOperationResult result )
    {
        if ( result.Error == SessionOperationError.SavedNotFlushed )
        {
            return new FixedWorkerNotice( WorkerNoticeId.DamagedCopyDeletionUnconfirmed );
        }

        if ( !result.Success )
        {
            return new FixedWorkerNotice( WorkerNoticeId.DamagedCopiesDeleteFailed );
        }

        var message = result.CleanupPending ? WorkerNoticeId.DamagedCopyImagesKept : WorkerNoticeId.DamagedCopiesDeleted;

        return new FixedWorkerNotice( message );
    }
}
