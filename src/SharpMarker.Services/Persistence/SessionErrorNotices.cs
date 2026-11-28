using System.Collections.Frozen;
using SharpMarker.Interaction.Operations;

namespace SharpMarker.Services.Persistence;

/// <summary>Keeps a session save or operation error typed until the display owner formats it.</summary>
public static class SessionErrorNotices
{
    /// <summary>The worker text key of each session save error.</summary>
    private static readonly FrozenDictionary<SaveError, WorkerCode> SaveCodes = new Dictionary<SaveError, WorkerCode>
    {
        [SaveError.Locked] = WorkerCode.Locked,
        [SaveError.Conflict] = WorkerCode.Conflict,
        [SaveError.InvalidExisting] = WorkerCode.InvalidExisting,
        [SaveError.MissingAsset] = WorkerCode.MissingAsset,
        [SaveError.AssetLimit] = WorkerCode.AssetLimit,
        [SaveError.InvalidDocument] = WorkerCode.InvalidDocument,
        [SaveError.Io] = WorkerCode.Io,
        [SaveError.TooLarge] = WorkerCode.TooLarge,
        [SaveError.FileSizeCap] = WorkerCode.FileSizeCap
    }.ToFrozenDictionary( );

    /// <summary>The worker text key of each named-session operation error.</summary>
    private static readonly FrozenDictionary<SessionOperationError, WorkerCode> OperationCodes = new Dictionary<SessionOperationError, WorkerCode>
    {
        [SessionOperationError.DestinationExists] = WorkerCode.DestinationExists,
        [SessionOperationError.SourceChanged] = WorkerCode.SourceChanged,
        [SessionOperationError.Locked] = WorkerCode.Locked,
        [SessionOperationError.SavedNotFlushed] = WorkerCode.SavedNotFlushed,
        [SessionOperationError.SaveFailed] = WorkerCode.SaveFailed,
        [SessionOperationError.LoadFailed] = WorkerCode.LoadFailed,
        [SessionOperationError.InvalidName] = WorkerCode.InvalidName,
        [SessionOperationError.Io] = WorkerCode.Io
    }.ToFrozenDictionary( );

    public static WorkerNotice Save( SaveError error ) => new WorkerCodeNotice( SaveCodes[error] );

    public static WorkerNotice Operation( SessionOperationError error ) => new WorkerCodeNotice( OperationCodes[error] );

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
