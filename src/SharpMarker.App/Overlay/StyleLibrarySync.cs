using SharpMarker.Config;
using SharpMarker.Interaction.Notices;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.Services.Styles;

namespace SharpMarker.App;

/// <summary>
/// Keeps the running overlay and styles.json consistent. It remembers the library and file version of the last load or save, so the
/// app's own writes are recognised, external edits are applied, saves never overwrite a newer file, and an unreadable file never
/// replaces the library in use. The file means what it says: a missing file is the built-in library.
/// </summary>
internal sealed class StyleLibrarySync( StyleLibraryStore store, InteractionController controller,
    Action<WorkerNotice, SettingsButton, Func<bool>> reportFailure )
{
    private const int OwnVersionLimit = 16;

    private readonly object _gate = new( );

    private StyleLibrary _library = StyleLibrary.BuiltIns;

    private SettingsVersion? _version;

    private int _epoch;

    private bool _failureCurrent;

    /// <summary>The overlay's own writes: queued libraries, and the file versions the latest of them left.</summary>
    private OwnWrites<StyleLibrary> _writes = new( OwnVersionLimit );

    /// <summary>The file version of the last load or save.</summary>
    internal SettingsVersion? Version
    {
        get
        {
            lock ( _gate )
            {
                return _version;
            }
        }
    }

    /// <summary>Counts the external libraries applied; a save queued before one was applied is stale.</summary>
    internal int Epoch
    {
        get
        {
            lock ( _gate )
            {
                return _epoch;
            }
        }
    }

    /// <summary>Records a library the overlay is about to save, on the owner thread, so the watcher can tell the write is its own.</summary>
    internal int Register( StyleLibrary library )
    {
        lock ( _gate )
        {
            _writes = _writes.Queue( library, out var token );

            return token;
        }
    }

    private void Release( int token )
    {
        lock ( _gate )
        {
            _writes = _writes.Release( token );
        }
    }

    private static bool Readable( SettingsReadResult<StyleLibrary> read ) => read.Error is null or SettingsError.NotFound;

    /// <summary>Loads the library at startup. A file that cannot be read starts the built-ins, as before; the next save replaces it.</summary>
    internal void Start( )
    {
        var read = store.Load( );
        lock ( _gate )
        {
            _library = read.Value!;
            _version = read.Version;
        }

        controller.ConfigureStyleLibrary( true );
        controller.ConfigureStyles( read.Value!.Presets, read.Value.Palettes, read.Value.Slots );
        _failureCurrent = !Readable( read );
        if ( _failureCurrent )
        {
            ReportFailure( StyleFailureCause.Restore, read.Error );
        }
    }

    /// <summary>Runs on the settings worker. The save is refused when it was queued before an external library was applied.</summary>
    internal SettingsWriteResult Save( StyleLibrary library, int epoch, int token = 0 )
    {
        try
        {
            return SaveCore( library, epoch );
        }
        finally
        {
            Release( token );
        }
    }

    private SettingsWriteResult SaveCore( StyleLibrary library, int epoch )
    {
        SettingsVersion? expected;
        lock ( _gate )
        {
            if ( epoch != _epoch )
            {
                return new( SettingsError.Conflict );
            }

            expected = _version;
        }

        var result = store.Save( library, expected );
        if ( result.Success )
        {
            lock ( _gate )
            {
                if ( epoch == _epoch )
                {
                    _library = library;
                    _version = result.Version;
                    // Its version is remembered, so a stale watcher read of it can be told from an external change.
                    _writes = _writes.Wrote( result.Version );
                }
            }
        }

        return result;
    }

    /// <summary>Handles a reload the watcher published, on the owner thread.</summary>
    internal void Changed( SettingsReadResult<StyleLibrary> read )
    {
        if ( Readable( read ) )
        {
            _failureCurrent = false;
            controller.RemoveDecision( DecisionKind.StyleLibrary );
        }

        lock ( _gate )
        {
            if ( read.Version == _version || _writes.IsWritten( read.Version ) )
            {
                return;
            }
        }

        if ( Readable( read ) )
        {
            Adopt( read );
        }
        else
        {
            ReportFailure( StyleFailureCause.Reload, read.Error );
        }
    }

    /// <summary>Handles a refused save: the file wins. Reads it again, applies it and says the change was not saved.</summary>
    internal void Conflicted( )
    {
        var read = store.Load( );
        if ( Readable( read ) )
        {
            Adopt( read, force: true );
            ReportFailure( StyleFailureCause.Conflict );
        }
        else
        {
            ReportFailure( StyleFailureCause.ConflictUnreadable, read.Error );
        }
    }

    /// <summary>A later readable library retires any held restore, reload or conflict failure.</summary>
    private void ReportFailure( StyleFailureCause problem, SettingsError? error = null )
    {
        _failureCurrent = true;
        var notice = new StyleLibraryFailureNotice( Path.GetFileName( store.WritePath ), problem, error );
        reportFailure( notice, SettingsButton.EditPresets, ( ) => _failureCurrent );
    }

    private void Adopt( SettingsReadResult<StyleLibrary> read, bool force = false )
    {
        _failureCurrent = false;
        var library = read.Value!;
        var shown = StyleLibraryFingerprint.Same( library, Current( ) );
        lock ( _gate )
        {
            _version = read.Version;
            var same = StyleLibraryFingerprint.Same( library, _library );
            var own = !force && !same && TakePending( library );
            if ( !force && (same || own || shown) )
            {
                // Unchanged, or the overlay's own save seen before that save returned: nothing to apply, and no queued save is stale.
                _library = library;

                return;
            }

            _library = library;
            _epoch += same ? 0 : 1;
        }

        controller.ConfigureStyles( library.Presets, library.Palettes, library.Slots );
    }

    /// <summary>Drops the pending own write the file matches, and every older one. Call under the gate.</summary>
    private bool TakePending( StyleLibrary library )
    {
        _writes = _writes.TakeQueued( queued => StyleLibraryFingerprint.Same( library, queued ), out var taken );

        return taken;
    }

    /// <summary>The library the overlay shows now, including edits whose save is still queued.</summary>
    private StyleLibrary Current( ) =>
        new( StyleLibrary.CurrentSchemaVersion, controller.State.StyleLibrary.Presets, controller.State.StyleLibrary.Palettes )
        {
            Slots = controller.State.StyleLibrary.PresetSlots
        };
}
