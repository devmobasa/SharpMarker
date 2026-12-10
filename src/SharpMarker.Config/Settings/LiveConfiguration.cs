namespace SharpMarker.Config;

/// <summary>The owner's accepted revision, separate from watcher reads and asynchronously queued writes.</summary>
public sealed class LiveConfiguration( ConfigurationStore store, ConfigLoadResult initial )
{
    private const int OwnVersionLimit = 64;

    private readonly object _writeGate = new( );

    // Only workers take the publication lock. Owner reads use immutable, atomically published metadata.
    private WriteChain? _writes;

    private sealed record WriteChain( SettingsVersion? Origin, SettingsVersion Latest, long Publication, OwnWrites<AppConfig> Current )
    {
        public bool Contains( ConfigLoadResult snapshot ) => snapshot.Version == Origin && snapshot.Observation <= Publication ||
                                                             Current.IsWritten( snapshot.Version );
    }

    public ConfigLoadResult Snapshot { get; private set; } = initial;

    public void ValidateFonts( FontCatalog fonts ) => Snapshot = fonts.Validate( Snapshot );

    public bool IsStale( ConfigLoadResult loaded ) => !loaded.HasFileError &&
                                                      loaded.Observation <
                                                      Math.Max( Snapshot.Observation, Volatile.Read( ref _writes )
                                                                                          ?.Publication ??
                                                                                      0 );

    public bool TryReload( ConfigLoadResult loaded )
    {
        if ( loaded.HasFileError || IsStale( loaded ) )
        {
            return false;
        }

        if ( loaded.Version == Snapshot.Version && loaded.ReadVersion == Snapshot.ReadVersion )
        {
            Snapshot = Snapshot with { Observation = loaded.Observation };

            return false;
        }

        Snapshot = loaded;

        return true;
    }

    public Func<SettingsWriteResult> PrepareSave( AppConfig config, string? runtimeBoard = null )
    {
        var captured = Snapshot with { Config = PersistedConfig( config, runtimeBoard ) };

        return ( ) =>
        {
            lock ( _writeGate )
            {
                var previous = Volatile.Read( ref _writes );
                var followsOwnWrite = previous?.Contains( captured ) == true;
                var expected = followsOwnWrite ? previous!.Latest : captured.Version;
                var result = captured.HasFileError ? new( SettingsError.InvalidJson ) : store.SaveSnapshot( captured with { Version = expected } );
                if ( result is { Success: true, Version: { } version } )
                {
                    var current = followsOwnWrite ? previous!.Current : new OwnWrites<AppConfig>( OwnVersionLimit );
                    var origin = followsOwnWrite ? previous!.Origin : captured.Version;
                    Volatile.Write( ref _writes, new( origin, version, result.Observation, current.Wrote( version ) ) );
                }

                return result;
            }
        };
    }

    /// <summary>The configuration this run uses: a launch's board, if given, as the board to start on, which the file keeps as it was.</summary>
    public AppConfig ForRuntime( string? board ) =>
        board is { } value ? Snapshot.Config with { Boards = Snapshot.Config.Boards with { Start = value } } : Snapshot.Config;

    /// <summary>The configuration to write: this run's, with the file's own start board in place of a launch's.</summary>
    public AppConfig PersistedConfig( AppConfig config, string? runtimeBoard ) =>
        runtimeBoard is not null ? config with { Boards = config.Boards with { Start = Snapshot.Config.Boards.Start } } : config;

    public void AcceptSave( AppConfig config, SettingsWriteResult result )
    {
        var writes = Volatile.Read( ref _writes );

        // A late acknowledgement cannot revoke a newer accepted external reload or a newer own write.
        if ( result.Success &&
             writes is not null &&
             result.Version == writes.Latest &&
             (Snapshot.Observation <= writes.Publication || Snapshot.Version == writes.Latest) )
        {
            Snapshot = Snapshot with
            {
                Observation = Math.Max( Snapshot.Observation, writes.Publication ),
                Config = config,
                AuthoredConfig = config with { Drawing = config.Drawing.Normalize( ) },
                ReadPath = Snapshot.WritePath,
                Version = result.Version,
                ReadVersion = result.Version
            };
        }
    }
}
