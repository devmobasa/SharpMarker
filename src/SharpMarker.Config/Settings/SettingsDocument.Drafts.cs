namespace SharpMarker.Config;

public sealed partial class SettingsDocument<T>
{
    /// <summary>The edited value while it is unsaved, with the version of the file it was edited from; none with nothing unsaved.</summary>
    public UnsavedEdit<T>? Unsaved
    {
        get
        {
            var state = Current;
            if ( !state.IsEdited || state.File?.Version is not { } version )
            {
                return null;
            }

            return new( state.Value, version );
        }
    }

    /// <summary>
    /// Takes back an edit kept from an earlier run, in its turn after the loads and saves asked for before it, and says whether it did: a
    /// document that is not loaded or holds edits of its own keeps what it has. The edit stays an edit of the version it was made from, so when
    /// the file has other content now, a save finds the conflict that a save in the earlier run would have found.
    /// </summary>
    public Task<bool> RestoreAsync( UnsavedEdit<T> edit )
    {
        ArgumentNullException.ThrowIfNull( edit );

        lock ( _gate )
        {
            return Queue( ( ) => Task.FromResult( Restore( edit ) ) );
        }
    }

    private bool Restore( UnsavedEdit<T> edit )
    {
        lock ( _gate )
        {
            if ( _state.IsEdited || _state.File is not { } file )
            {
                return false;
            }

            var value = _policy.Normalize( edit.Value );
            var restored = _state with
            {
                Value = value,
                Canonical = _policy.Canonical( value ),
                Revision = _state.Revision + 1,
                Loads = _state.Loads + 1
            };

            // Someone may have made the same change to the file since, which leaves nothing to save and nothing in conflict.
            if ( restored.IsEdited )
            {
                var moved = HasMoved( file, edit.Version );
                restored = restored with
                {
                    File = moved ? file with { Version = edit.Version } : file,
                    Status = _policy.Status( DocumentStatusKind.Unsaved ),
                    Conflict = moved
                };
            }

            _state = restored;

            return true;
        }
    }

    /// <summary>
    /// Whether the file no longer has the content at <paramref name="version"/>. A file that no ordinary save may replace says so on its own,
    /// which its own choices answer, so it is never in conflict as well.
    /// </summary>
    private static bool HasMoved( DocumentFile<T> file, SettingsVersion version )
    {
        if ( file.Broken is not null || file.Unsupported is not null )
        {
            return false;
        }

        return file.Version?.HasContentOf( version ) != true;
    }
}
