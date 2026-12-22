namespace SharpMarker.Config;

public sealed partial class SettingsDocument<T>
{
    /// <summary>
    /// Follows a file that another program may have changed, in its turn after the loads and saves asked for before it, and says whether the
    /// document took it. With nothing unsaved it takes the new content. With edits, or with <paramref name="keep"/> for something unsaved that
    /// the document does not know of, it keeps what it has and says at once that the file is in conflict, as a save would find. A file that
    /// cannot be read is left alone, as its writer may not be done with it.
    /// </summary>
    public Task<bool> FollowAsync( bool keep = false )
    {
        lock ( _gate )
        {
            return Queue( ( ) => FollowCoreAsync( keep ) );
        }
    }

    private async Task<bool> FollowCoreAsync( bool keep )
    {
        var file = await _policy
            .LoadAsync( )
            .ConfigureAwait( false );

        lock ( _gate )
        {
            if ( _state.File is not { } known || file is not { Version: { } version, Broken: null, Unsupported: null } )
            {
                return false;
            }

            if ( known.Version?.HasContentOf( version ) == true )
            {
                KeepUnchangedFile( known with { Version = version } );

                return false;
            }

            if ( _state.IsEdited || keep )
            {
                KeepOverChangedFile( file, known.Version ?? new( version.Path, "" ) );

                return false;
            }

            Take( file );

            return true;
        }
    }

    /// <summary>The file has the content the document knows, perhaps again, so a save may go over it as it stands and nothing is in conflict.</summary>
    private void KeepUnchangedFile( DocumentFile<T> file )
    {
        var status = _state.Status;
        if ( _state.Conflict )
        {
            status = _state.IsEdited ? _policy.Status( DocumentStatusKind.Unsaved ) : file.Status;
        }

        _state = _state with { File = file, Status = status, Conflict = false };
    }

    /// <summary>
    /// The document knows the changed file but stays at the version it was edited from, so that an ordinary save is refused until the conflict
    /// is answered.
    /// </summary>
    private void KeepOverChangedFile( DocumentFile<T> file, SettingsVersion edited )
    {
        _state = _state with
        {
            File = file with { Version = edited },
            Status = _policy.Status( DocumentStatusKind.Unsaved ),
            Conflict = true
        };
    }
}
