using System.Collections.Immutable;

namespace SharpMarker.Config;

/// <summary>
/// One settings file edited in memory. Edits are compared by value with what was last loaded or saved, loads and saves run one at a time
/// in the order they were asked for, a save carries the version that was loaded, and a failed save keeps every edit. Problems are reported
/// through <see cref="Status"/>, never thrown. What differs between kinds of file comes from an <see cref="ISettingsDocumentPolicy{T}"/>;
/// the configuration and the style library documents are instances of this one machine.
/// </summary>
public sealed partial class SettingsDocument<T> where T : class
{
    /// <summary>
    /// Everything the document holds, replaced whole under the gate by each step: the edited value and its canonical bytes, the bytes of
    /// what was last loaded or saved, that file, the edit revision, how many loads took the file, the status, and whether the file was
    /// found changed under the edits. Only a load, a save, a restored draft, following the file and an overwrite that the reread file refuses
    /// write the conflict flag, so it stays set through edits and refused reloads until an overwrite, a discard or the file as it was.
    /// </summary>
    private sealed record State( T Value, byte[] Canonical, byte[] Baseline, DocumentFile<T>? File, long Revision, long Loads, DocumentStatus Status,
        bool Conflict )
    {
        /// <summary>Whether the edited value differs by value from the last loaded or saved one; an edit undone by hand is clean again.</summary>
        internal bool IsEdited => !Canonical
            .AsSpan( )
            .SequenceEqual( Baseline );
    }

    /// <summary>What a save writes, as the document held it when the save started.</summary>
    private sealed record Snapshot( T Value, byte[] Canonical, long Revision, SettingsVersion? Version );

    private readonly object _gate = new( );

    private readonly ISettingsDocumentPolicy<T> _policy;

    private Task _operations = Task.CompletedTask;

    private State _state;

    public SettingsDocument( ISettingsDocumentPolicy<T> policy )
    {
        _policy = policy;
        var initial = policy.Initial;
        var canonical = policy.Canonical( initial );
        _state = new( initial, canonical, canonical, null, 0, 0, policy.Status( DocumentStatusKind.Loading ), false );
    }

    /// <summary>The edited value.</summary>
    public T Value => Current.Value;

    /// <summary>The value as last loaded or saved, without the unsaved edits; <see langword="null"/> before the first load.</summary>
    public T? SavedValue => Current.File?.Value;

    /// <summary>Whether the edited value differs by value from the last loaded or saved one; an edit undone by hand is clean again.</summary>
    public bool Dirty => Current.IsEdited;

    public DocumentStatus Status => Current.Status;

    /// <summary>The version of the file that the value was loaded from, saved as or edited from, which a save expects to find.</summary>
    public SettingsVersion? Version => Current.File?.Version;

    /// <summary>
    /// What the file, as last read or written, holds that could not be used. An edit leaves it, and so does a restored draft; only a read or
    /// a save of the file changes it.
    /// </summary>
    public ImmutableArray<SettingsIssue> FileIssues => Current.File?.Issues ?? [];

    /// <summary>The file changed since it was loaded, so an ordinary save is refused; the edits are retained.</summary>
    public bool SaveConflict => Current.Conflict;

    /// <summary>The file exists but cannot be read; saving needs an explicit replacement.</summary>
    public bool BrokenFile => Current.File?.Broken is not null;

    /// <summary>How many times the document took new content: each load, reload, discard and restored draft, counted as it takes it.</summary>
    public long Loads => Current.Loads;

    private State Current
    {
        get
        {
            lock ( _gate )
            {
                return _state;
            }
        }
    }

    /// <summary>
    /// Reads the file again and says whether the document took it. Unsaved edits are kept unless <paramref name="discard"/> is set. The
    /// reload is decided in its turn, after the loads and saves asked for before it, so a save that is still being written can leave nothing
    /// unsaved for it to keep.
    /// </summary>
    public Task<bool> ReloadAsync( bool discard = false )
    {
        lock ( _gate )
        {
            var revision = _state.Revision;

            return Queue( ( ) => ReloadCoreAsync( revision, discard ) );
        }
    }

    /// <summary>Applies an edit. An edit that leaves the value as it was, by value, changes nothing.</summary>
    public void Update( Func<T, T> change )
    {
        lock ( _gate )
        {
            var next = _policy.Normalize( change( _state.Value ) );
            var canonical = _policy.Canonical( next );
            if ( canonical
                .AsSpan( )
                .SequenceEqual( _state.Canonical ) )
            {
                return;
            }

            _state = _state with
            {
                Value = next,
                Canonical = canonical,
                Revision = _state.Revision + 1,
                Status = _policy.Status( DocumentStatusKind.Unsaved )
            };
        }
    }

    /// <summary>
    /// Writes the edited value and says whether the file now holds it. <paramref name="overwrite"/> reads the file again and writes over the
    /// version it finds; <paramref name="replaceBrokenFile"/> lets the save replace a file that cannot be read.
    /// </summary>
    public Task<bool> SaveAsync( bool overwrite = false, bool replaceBrokenFile = false )
    {
        lock ( _gate )
        {
            return Queue( ( ) => SaveCoreAsync( overwrite, replaceBrokenFile ) );
        }
    }

    /// <summary>
    /// The reload asked for at <paramref name="revision"/>, in its turn: an edit made since supersedes it, and edits kept from before it
    /// block it unless it discards them.
    /// </summary>
    private async Task<bool> ReloadCoreAsync( long revision, bool discard )
    {
        lock ( _gate )
        {
            var refusal = ReloadRefusal( revision, discard );
            if ( refusal is not null )
            {
                _state = _state with { Status = _policy.Status( refusal.Value ) };

                return false;
            }
        }

        return await LoadFileAsync( revision )
            .ConfigureAwait( false );
    }

    private DocumentStatusKind? ReloadRefusal( long revision, bool discard )
    {
        if ( revision != _state.Revision )
        {
            return DocumentStatusKind.ReloadSuperseded;
        }

        if ( _state.IsEdited && !discard )
        {
            return DocumentStatusKind.ReloadBlocked;
        }

        return null;
    }

    /// <summary>Takes the file, unless an edit was made after the reload was asked for at <paramref name="revision"/>.</summary>
    private async Task<bool> LoadFileAsync( long revision )
    {
        var file = await _policy
            .LoadAsync( )
            .ConfigureAwait( false );

        lock ( _gate )
        {
            if ( revision != _state.Revision )
            {
                _state = _state with { Status = _policy.Status( DocumentStatusKind.ReloadSuperseded ) };

                return false;
            }

            Take( file );

            return true;
        }
    }

    /// <summary>Shows what the file holds, with nothing unsaved; the caller holds the gate.</summary>
    private void Take( DocumentFile<T> file )
    {
        var canonical = _policy.Canonical( file.Value );
        _state = _state with
        {
            Value = file.Value,
            Canonical = canonical,
            Baseline = canonical,
            File = file,
            Loads = _state.Loads + 1,
            Status = file.Status,
            Conflict = false
        };
    }

    private async Task<bool> SaveCoreAsync( bool overwrite, bool replaceBrokenFile )
    {
        var snapshot = Admit( replaceBrokenFile );
        if ( snapshot is null )
        {
            return false;
        }

        var expected = snapshot.Version;
        if ( overwrite )
        {
            var current = await _policy
                .LoadAsync( )
                .ConfigureAwait( false );

            var refusal = Refusal( current, replaceBrokenFile );
            if ( refusal is not null )
            {
                Refuse( current, refusal );

                return false;
            }

            expected = current.Version;
        }

        var result = await WriteAsync( snapshot.Value, expected )
            .ConfigureAwait( false );

        return Finish( snapshot, result );
    }

    /// <summary>
    /// Writes <paramref name="value"/> on a worker over the file at <paramref name="expected"/>. A save that never learned which version
    /// the file was at, as after a read that failed, is refused rather than written over whatever the file holds.
    /// </summary>
    private Task<SettingsWriteResult> WriteAsync( T value, SettingsVersion? expected )
    {
        if ( expected is null )
        {
            return Task.FromResult( new SettingsWriteResult( SettingsError.Io ) );
        }

        return Task.Run( ( ) => _policy.Save( value, expected ) );
    }

    /// <summary>What the save writes, or <see langword="null"/> when it may not start; the status then says why.</summary>
    private Snapshot? Admit( bool replaceBrokenFile )
    {
        lock ( _gate )
        {
            var file = _state.File;
            if ( file is null )
            {
                _state = _state with { Status = _policy.Status( DocumentStatusKind.LoadRequired ) };

                return null;
            }

            var refusal = Refusal( file, replaceBrokenFile ) ?? _policy.Validate( _state.Value );
            if ( refusal is not null )
            {
                _state = _state with { Status = refusal };

                return null;
            }

            return new( _state.Value, _state.Canonical, _state.Revision, file.Version );
        }
    }

    /// <summary>Why no save may replace <paramref name="file"/>: a newer schema, a symbolic link, or a broken file that the save does not replace.</summary>
    private static DocumentStatus? Refusal( DocumentFile<T> file, bool replaceBrokenFile )
    {
        if ( file.Unsupported is not null )
        {
            return file.Unsupported;
        }

        return replaceBrokenFile ? null : file.Broken;
    }

    /// <summary>The file read for an overwrite refuses it. The document now knows that file, and the conflict the overwrite answered is over.</summary>
    private void Refuse( DocumentFile<T> current, DocumentStatus refusal )
    {
        lock ( _gate )
        {
            _state = _state with { File = current, Status = refusal, Conflict = false };
        }
    }

    /// <summary>Records the write's result; edits made while it ran stay unsaved.</summary>
    private bool Finish( Snapshot snapshot, SettingsWriteResult result )
    {
        lock ( _gate )
        {
            if ( !result.Success )
            {
                var failed = _policy.Status( DocumentStatusKind.SaveFailed, result.Error );
                _state = _state with { Status = failed, Conflict = result.Error == SettingsError.Conflict };

                return false;
            }

            var status = SavedStatus( snapshot.Revision == _state.Revision );
            _state = _state with
            {
                Baseline = snapshot.Canonical,
                File = new( snapshot.Value, result.Version, status ) { Issues = result.Issues },
                Status = status,
                Conflict = false
            };

            return true;
        }
    }

    private DocumentStatus SavedStatus( bool current )
    {
        if ( current )
        {
            return _policy.Status( DocumentStatusKind.Saved );
        }

        return _policy.Status( DocumentStatusKind.SavedSnapshot );
    }

    private Task<bool> Queue( Func<Task<bool>> action )
    {
        var previous = _operations;
        var next = Task.Run( async ( ) =>
        {
            // Waiting for the step before without taking its outcome keeps one step at a time, and a step that faulted fails alone.
            await Task
                .WhenAny( previous )
                .ConfigureAwait( false );

            return await action( )
                .ConfigureAwait( false );
        } );

        _operations = next;

        return next;
    }
}
