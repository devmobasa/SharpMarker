using System.Collections.Frozen;
using SharpMarker.Config.Storage;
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

    /// <summary>The worker text key of each storage cause that says more than the plain error does.</summary>
    private static readonly FrozenDictionary<StorageFailureCause, WorkerCode> CauseCodes = new Dictionary<StorageFailureCause, WorkerCode>
    {
        [StorageFailureCause.DiskFull] = WorkerCode.DiskFull,
        [StorageFailureCause.NotPermitted] = WorkerCode.NotPermitted,
        [StorageFailureCause.FolderMissing] = WorkerCode.FolderMissing
    }.ToFrozenDictionary( );

    public static WorkerNotice Save( SaveError error ) => Save( error, null );

    public static WorkerNotice Operation( SessionOperationError error ) => Operation( error, null );

    /// <summary>The error's caption, or its cause's when a plain I/O error has one; only the cause is kept, so equal failures give equal notices.</summary>
    public static WorkerNotice Save( SaveError error, StorageFailure? failure ) =>
        new WorkerCodeNotice( error == SaveError.Io ? Narrowed( SaveCodes[error], failure ) : SaveCodes[error] );

    public static WorkerNotice Operation( SessionOperationError error, StorageFailure? failure ) =>
        new WorkerCodeNotice( error == SessionOperationError.Io ? Narrowed( OperationCodes[error], failure ) : OperationCodes[error] );

    private static WorkerCode Narrowed( WorkerCode plain, StorageFailure? failure ) =>
        failure is not null && CauseCodes.TryGetValue( failure.Cause, out var cause ) ? cause : plain;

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
