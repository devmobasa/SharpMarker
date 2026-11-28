using SharpMarker.Domain;
using SharpMarker.Interaction.Sessions;

namespace SharpMarker.Services.Persistence;

public sealed partial class SessionOperations
{
    /// <summary>Saves first, deletes only the copies explicitly confirmed, then saves again to collect images no root needs.</summary>
    public SessionOperationResult RemoveDamagedCopies( SessionStore source, StoredSession state, DamagedSessionCopies confirmed,
        IReadOnlyDictionary<AssetId, byte[]>? newAssets = null )
    {
        if ( confirmed.ReadFailed || confirmed.SessionPath != source.Path || confirmed.Copies.IsDefaultOrEmpty )
        {
            return new( null, SessionOperationError.SourceChanged );
        }

        var saved = source.SaveRetained( state, newAssets );
        if ( !saved.Success )
        {
            var active = saved.Value is { } published ? new ActiveSession( source.Path, published ) : null;

            return new( active, SessionOperationError.SaveFailed ) { SaveError = saved.Error };
        }

        var kept = saved.Value!;
        var error = source.DeleteDamagedCopies( kept, confirmed );
        if ( error is not null )
        {
            return new( new( source.Path, kept ), error );
        }

        var collected = source.SaveRetained( kept, null );
        if ( collected.Value is not { } updated )
        {
            return new( new( source.Path, kept ), SessionOperationError.SaveFailed ) { SaveError = collected.Error, CleanupPending = true };
        }

        kept.Dispose( );
        if ( !collected.Success )
        {
            return new( new( source.Path, updated ), SessionOperationError.SavedNotFlushed ) { SaveError = collected.Error, CleanupPending = true };
        }

        return Remember( new( source.Path, updated ), opened: false ) with { CleanupPending = collected.CleanupDeferred };
    }
}
