using SharpMarker.Config.Storage;
using SharpMarker.Services.Persistence;

namespace SharpMarker.App;

/// <summary>
/// Why a session operation failed, as values that a notice can keep, compare and word in any language. The exception stays with the result,
/// which goes to the log.
/// </summary>
internal sealed record SessionFailureReason( SessionOperationError? Operation, SaveError? Save, LoadError? Load, StorageFailureCause Cause )
{
    internal static SessionFailureReason Of( SessionOperationResult result ) =>
        new( result.Error, result.SaveError, result.LoadError, CauseOf( result.Failure ) );

    internal static SessionFailureReason Of( LoadResult result ) => new( null, null, result.Error, CauseOf( result.Failure ) );

    /// <summary>Whether the error is the plain "could not read or write", which a known cause explains better.</summary>
    internal bool IsStorage => Save is null or SaveError.Io && (Load is null or LoadError.Io);

    /// <summary>The name for the log, the same in every language: the storage cause where it says more than the error, else the error.</summary>
    internal string Name
    {
        get
        {
            if ( IsNamedByCause )
            {
                return Cause.ToString( );
            }

            if ( Save is { } save )
            {
                return save.ToString( );
            }

            if ( Load is { } load )
            {
                return load.ToString( );
            }

            return (Operation ?? SessionOperationError.Io).ToString( );
        }
    }

    private bool IsNamedByCause
    {
        get
        {
            if ( !IsStorage )
            {
                return false;
            }

            return Cause is StorageFailureCause.DiskFull or StorageFailureCause.NotPermitted or StorageFailureCause.FolderMissing;
        }
    }

    private static StorageFailureCause CauseOf( StorageFailure? failure ) => failure?.Cause ?? StorageFailureCause.Other;
}
