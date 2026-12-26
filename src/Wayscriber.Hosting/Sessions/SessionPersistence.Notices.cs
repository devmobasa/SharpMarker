using System.Collections.Immutable;
using Wayscriber.Domain;
using Wayscriber.Interaction.Operations;
using Wayscriber.Services.Persistence;

namespace Wayscriber.Hosting;

public sealed partial class SessionPersistence
{
    /// <summary>Builds the notice for a failed save other than unconfirmed durability; hosts supply localized wording.</summary>
    public Func<SessionOperationResult, WorkerNotice> SaveFailureNotice { get; init; } = DefaultSaveFailureNotice;

    public WorkerNotice? StorageWarning => SessionStorageNotices.Storage( _stored );

    /// <summary>Why the session in use came from its backup; none for one read from its own file, or saved since.</summary>
    public OpenedBackup? OpenedBackup => _stored?.OpenedBackup;

    public ImmutableArray<HistoryWarning> LostUndo => _stored?.LostUndo ?? [];

    public ImmutableArray<AssetId> MissingImages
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

    private WorkerNotice SaveFailure( SessionOperationResult result )
    {
        if ( result.Error == SessionOperationError.SavedNotFlushed )
        {
            return new FixedWorkerNotice( WorkerNoticeId.SessionDurabilityWarning );
        }

        return SaveFailureNotice( result );
    }

    private static WorkerNotice DefaultSaveFailureNotice( SessionOperationResult result ) =>
        new SessionSaveFailedNotice( new DiagnosticWorkerNotice( SessionFailureReason.Of( result ).Name ) );
}
