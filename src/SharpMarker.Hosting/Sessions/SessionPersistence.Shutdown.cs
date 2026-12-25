using System.Collections.Immutable;
using SharpMarker.Config.Storage;
using SharpMarker.Domain;
using SharpMarker.Foundation;
using SharpMarker.Services;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Hosting;

/// <summary>The final save at shutdown, and the recovery copy written when it does not land.</summary>
public sealed partial class SessionPersistence
{
    /// <summary>
    /// The largest recovery copy. The user's own limit does not hold here, because nothing else keeps the edits that a smaller limit refused.
    /// </summary>
    public long RecoveryFileBytes { get; set; } = StorageLimits.SessionRootBytes;

    /// <summary>
    /// The final save. Returns the recovery copy that holds the latest edits when that save did not land, or null when it did.
    /// <paramref name="drain"/> handles every result that has arrived, on the owner thread. The final save needs it up to three times, each
    /// time after a wait for the running save.
    /// </summary>
    /// <exception cref="SessionRecoveryException">Neither the session nor a recovery copy could be written.</exception>
    public string? Finish( Session snapshot, Action drain, TimeSpan timeout )
    {
        if ( !Saving && (!Dirty || IsUnused( snapshot )) )
        {
            return null;
        }

        var begun = System.Diagnostics.Stopwatch.GetTimestamp( );
        var recoveryReserve = TimeSpan.FromTicks( Math.Min( timeout.Ticks / 2, TimeSpan.FromSeconds( 10 )
            .Ticks ) );

        TimeSpan Remaining( bool reserveRecovery = false ) => TimeSpan.FromTicks( Math.Max( 0,
            (timeout - (reserveRecovery ? recoveryReserve : TimeSpan.Zero) - System.Diagnostics.Stopwatch.GetElapsedTime( begun )).Ticks ) );

        try
        {
            ShutdownWait.For( Running, Remaining( reserveRecovery: true ) );
            drain( );

            // All primary flights share one deadline, including a queued explicit save.
            ShutdownWait.For( Running, Remaining( reserveRecovery: true ) );
            drain( );
            if ( Dirty && !Saving )
            {
                Save( snapshot );
                ShutdownWait.For( Running, Remaining( reserveRecovery: true ) );
                drain( );
            }
        }
        catch ( Exception error ) when ( !FailureCause.IsOutOfMemory( error ) )
        {
            // A completion unrelated to saving may fail after the latest revision was published.
        }

        var kept = !Dirty || _versions.IsInPlace || IsUnused( snapshot );

        return kept ? null : SaveRecovery( snapshot, Remaining( ) );
    }

    private string SaveRecovery( Session snapshot, TimeSpan timeout )
    {
        var captured = RetainSnapshot( snapshot );
        var recoveryName = Path.GetFileName( SessionClearing.RecoveryPath( ActivePath ) );
        var destination = Path.Combine( _recoveryDirectory, recoveryName );
        var newAssets = _newAssets;
        var policy = Policy with { MaximumFileBytes = RecoveryFileBytes };
        var recovery = Task.Factory.StartNew( ( ) => WriteRecovery( captured, destination, newAssets, policy ), CancellationToken.None,
            TaskCreationOptions.LongRunning | TaskCreationOptions.DenyChildAttach, TaskScheduler.Default );

        try
        {
            ShutdownWait.For( recovery, timeout );
        }
        catch ( Exception error ) when ( error is not SessionRecoveryException && !FailureCause.IsOutOfMemory( error ) )
        {
            var failure = StorageFailure.From( destination, error );
            var result = new SessionOperationResult( null, SessionOperationError.SaveFailed ) { Failure = failure };

            throw new SessionRecoveryException( result, DescribeFailure( result ) );
        }

        return recovery
            .GetAwaiter( )
            .GetResult( );
    }

    /// <summary>Writes the recovery copy on a worker. One that is too large with its undo history is written without it.</summary>
    private string WriteRecovery( StoredSession captured, string destination, ImmutableDictionary<AssetId, byte[]> newAssets, SessionStorePolicy policy )
    {
        using var owned = captured;
        FileOperations.Durable.CreatePrivateDirectory( _recoveryDirectory );
        using var reservations = new SessionReservations( null );
        if ( !reservations.Reserve( destination ) )
        {
            throw new IOException( "Recovery destination is active in another Wayscriber instance." );
        }

        var result = new SessionOperations( Files, _time, policy: policy ).SaveRecovery( captured, destination, newAssets );
        if ( policy.PersistHistory && result.SaveError is (SaveError.TooLarge or SaveError.FileSizeCap) )
        {
            var drawingOnly = policy with { PersistHistory = false };
            result = new SessionOperations( Files, _time, policy: drawingOnly ).SaveRecovery( captured, destination, newAssets );
        }

        using var published = result.Active?.Value;
        if ( !result.Success )
        {
            throw new SessionRecoveryException( result, DescribeFailure( result ) );
        }

        return result.Active!.Path;
    }
}
