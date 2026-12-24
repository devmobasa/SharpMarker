using SharpMarker.Domain;

namespace SharpMarker.Services.Persistence;

public sealed partial class SessionOperations
{
    /// <summary>
    /// Saves an empty session over the saved <paramref name="drawing"/>, with its identity and image folder, and leaves nothing of the drawing
    /// in the backup or the folder. Images that a damaged copy may still need stay without a word, as they do after every save.
    /// </summary>
    internal SessionOperationResult SaveEmpty( SessionStore store, StoredSession drawing, Session? initial )
    {
        var name = Path
            .GetFileNameWithoutExtension( store.Path )
            .Trim( );

        if ( !SessionNames.IsValid( name ) )
        {
            return new( null, SessionOperationError.InvalidName );
        }

        var empty = initial ?? Session.Create( name, _time );
        empty = empty with { Info = empty.Info with { Id = drawing.Session.Info.Id, Name = name } };
        var saved = store.SaveReplacing( new( empty, drawing.Revision, drawing.AssetsDir, drawing.SavedAtUtc ) );
        if ( saved.Value is not { } value )
        {
            return new( null, SessionOperationError.SaveFailed ) { SaveError = saved.Error, Failure = saved.Failure };
        }

        var active = new ActiveSession( store.Path, value );
        if ( !saved.Success )
        {
            return new( active, SessionOperationError.SavedNotFlushed ) { SaveError = saved.Error, Failure = saved.Failure };
        }

        return Remember( active, opened: true ) with { CleanupPending = saved.CleanupDeferred && store.InspectDamagedCopies( ).Copies.IsEmpty };
    }

    /// <summary>
    /// The drawing to go on with in its own file after <see cref="SaveEmpty"/> was refused. An empty session that took the file before it
    /// failed is saved over with the drawing; null when that fails too, or when another writer has changed the file since.
    /// </summary>
    internal static ActiveSession? KeepDrawing( SessionStore store, ActiveSession drawing, SessionOperationResult refused )
    {
        if ( refused.Active is not { } emptied )
        {
            return drawing;
        }

        using var again = drawing.Value with { Revision = emptied.Value.Revision };
        var saved = store.SaveReplacing( again );
        emptied.Value.Dispose( );
        if ( !saved.Success )
        {
            saved.Value?.Dispose( );

            return null;
        }

        drawing.Value.Dispose( );

        return new( drawing.Path, saved.Value! );
    }

    /// <summary>
    /// Removes the recovery copy just made of <paramref name="drawing"/>, once the drawing's own file is read and still holds it. A copy that
    /// changed or cannot be removed stays, because it is a good one.
    /// </summary>
    internal void RemoveSpareCopy( SessionStore store, StoredSession drawing, ActiveSession copy )
    {
        try
        {
            using var copies = new SessionStore( copy.Path, _files, _time, _policy );
            var original = CaptureSource( store, drawing, rename: true, null );
            var made = CaptureSource( copies, copy.Value, rename: true, null );
            if ( original.Error is null && made.Snapshot is { } snapshot && RemoveSource( copies, copy.Value, snapshot ) )
            {
                catalogue?.Remove( copy.Path );
            }
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException )
        {
            // The copy stays.
        }
    }
}
