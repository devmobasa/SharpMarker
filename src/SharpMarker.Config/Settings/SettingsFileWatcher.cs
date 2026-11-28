using System.Collections.Immutable;
using System.Threading.Channels;

namespace SharpMarker.Config;

/// <summary>How the watch itself changed since the last publication: directories it newly cannot watch, and whether one came back.</summary>
public sealed record WatchHealth( ImmutableArray<string> Lost, bool Recovered );

/// <summary>
/// Watches settings files through the chain of directories above each file and above each link's target, so a replaced link, a moved
/// directory or a file written through a link is seen. A watch that fails is retried with a growing delay, and one that comes back is
/// trusted only after a quiet probation; <see cref="DirectoryWatch"/> holds those rules. One worker, timed by the given clock, settles each
/// burst of changes, subscribes again and then calls the publisher. The configuration and the style library both watch through it.
/// </summary>
public sealed class SettingsFileWatcher : IAsyncDisposable
{
    private static readonly TimeSpan Settle = TimeSpan.FromMilliseconds( 150 );

    private readonly Func<IEnumerable<string>> _paths;

    private readonly Func<WatchHealth, CancellationToken, Task> _publish;

    private readonly TimeProvider _time;

    /// <summary>Each directory of the chain that is watched or remembers a failure; written by <see cref="Move"/> alone, on the worker.</summary>
    private readonly Dictionary<string, DirectoryWatch> _directories = new( StringComparer.Ordinal );

    private readonly Channel<bool> _changes = Channel.CreateBounded<bool>( new BoundedChannelOptions( 1 )
    {
        FullMode = BoundedChannelFullMode.DropWrite,
        SingleReader = true
    } );

    private readonly CancellationTokenSource _stop = new( );

    private readonly Task _worker;

    private readonly object _gate = new( );

    private Task? _disposal;

    private int _lost;

    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, byte> _failures = new( );

    private string[] _targets = [];

    private readonly HashSet<string> _reported = new( StringComparer.Ordinal );

    /// <param name="paths">The files to watch, asked again at each subscription, as a store may switch files.</param>
    /// <param name="publish">Runs on the worker first and after every settled change or retry, with what changed in the watch.</param>
    public SettingsFileWatcher( Func<IEnumerable<string>> paths, Func<WatchHealth, CancellationToken, Task> publish, TimeProvider time )
    {
        _paths = paths;
        _publish = publish;
        _time = time;
        try
        {
            Subscribe( );
            _worker = Task.Run( Run );
        }
        catch
        {
            DisposeWatchers( );
            _stop.Dispose( );

            throw;
        }
    }

    /// <summary>Makes the worker settle, subscribe and publish as after a change.</summary>
    public void Wake( ) => _changes.Writer.TryWrite( true );

    /// <summary>The watcher of <paramref name="directory"/>, if it has one; read on the worker, or before it subscribes again.</summary>
    internal FileSystemWatcher? WatcherOf( string directory ) => Of( directory ).Watcher;

    private IEnumerable<string> Targets( )
    {
        foreach ( var path in _paths( ) )
        {
            yield return path;
            string? resolved = null;
            try
            {
                resolved = Storage.NativeFiles.ResolvePath( path );
            }
            catch ( IOException )
            {
                // The store reports bad links as typed read issues. Watch the chosen link's directory for repairs.
            }

            if ( resolved is not null )
            {
                yield return resolved;
            }
        }
    }

    /// <summary>
    /// Takes the chain again and moves each directory by what happened since the last turn, in this order: a change in the chain's
    /// structure, a watcher's error, leaving the chain or the time passed, and then a watch of each directory that is due for one.
    /// </summary>
    private void Subscribe( )
    {
        _targets = Targets( )
            .Distinct( StringComparer.Ordinal )
            .ToArray( );

        var chain = Chain( _targets );
        var now = _time.GetTimestamp( );
        if ( Interlocked.Exchange( ref _lost, 0 ) != 0 )
        {
            MoveEach( DirectoryWatchEvent.Restructured, now );
        }

        foreach ( var failed in _failures.Keys.ToArray( ) )
        {
            Move( failed, DirectoryWatchEvent.Error, now );
            _failures.TryRemove( failed, out _ );
        }

        foreach ( var directory in _directories.Keys.ToArray( ) )
        {
            Move( directory, chain.Contains( directory ) ? DirectoryWatchEvent.Turn : DirectoryWatchEvent.Left, now );
        }

        foreach ( var directory in chain )
        {
            if ( Of( directory ).IsDueForWatch( now ) )
            {
                Move( directory, Watch( directory ), now );
            }
        }
    }

    /// <summary>The directories that exist above each target.</summary>
    private static HashSet<string> Chain( string[] targets )
    {
        var directories = new HashSet<string>( StringComparer.Ordinal );
        foreach ( var target in targets )
        {
            var directory = Path.GetDirectoryName( target );
            while ( directory is not null )
            {
                if ( Directory.Exists( directory ) )
                {
                    directories.Add( directory );
                }

                directory = Path.GetDirectoryName( directory );
            }
        }

        return directories;
    }

    private DirectoryWatch Of( string directory ) => _directories.GetValueOrDefault( directory, DirectoryWatch.Unwatched );

    private void MoveEach( DirectoryWatchEvent change, long now )
    {
        foreach ( var directory in _directories.Keys.ToArray( ) )
        {
            Move( directory, change, now );
        }
    }

    /// <summary>
    /// The one writer of the directories' states: moves <paramref name="directory"/> by <paramref name="change"/>, disposes a watcher its
    /// next state no longer holds, and keeps no entry for a directory that ends unwatched.
    /// </summary>
    private void Move( string directory, DirectoryWatchEvent change, long now )
    {
        var watch = Of( directory );
        var next = watch.After( change, now, _time.TimestampFrequency );
        if ( watch.Watcher is { } watcher && !ReferenceEquals( watcher, next.Watcher ) )
        {
            watcher.Dispose( );
        }

        if ( next == DirectoryWatch.Unwatched )
        {
            _directories.Remove( directory );

            return;
        }

        _directories[directory] = next;
    }

    /// <summary>Watches <paramref name="directory"/>, and says whether that worked.</summary>
    private DirectoryWatchEvent Watch( string directory )
    {
        FileSystemWatcher? watcher = null;
        try
        {
            // Linux may report an inaccessible directory asynchronously after EnableRaisingEvents.
            // Prove directory access before declaring a retry recovered, even when the watched bytes did not change.
            using ( var access = Directory
                       .EnumerateFileSystemEntries( directory )
                       .GetEnumerator( ) )
            {
                _ = access.MoveNext( );
            }

            watcher = new FileSystemWatcher( directory )
            {
                IncludeSubdirectories = false,
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.Attributes
            };

            watcher.Created += Changed;
            watcher.Changed += Changed;
            watcher.Deleted += Changed;
            watcher.Renamed += Renamed;
            watcher.Error += Failed;
            watcher.EnableRaisingEvents = true;

            return new DirectoryWatchEvent.WatchSucceeded( watcher );
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException ||
                                         error is ArgumentException && !Directory.Exists( directory ) )
        {
            watcher?.Dispose( );

            return DirectoryWatchEvent.Failed;
        }
    }

    private bool IsRelevant( string path ) => _targets.Any( target => target == path ||
                                                                      target.StartsWith(
                                                                          path.TrimEnd( Path.DirectorySeparatorChar ) + Path.DirectorySeparatorChar,
                                                                          StringComparison.Ordinal ) );

    private void Changed( object sender, FileSystemEventArgs args )
    {
        if ( IsRelevant( args.FullPath ) )
        {
            if ( args.ChangeType is WatcherChangeTypes.Deleted or WatcherChangeTypes.Created && _targets.All( target => target != args.FullPath ) )
            {
                Interlocked.Exchange( ref _lost, 1 );
            }

            _changes.Writer.TryWrite( true );
        }
    }

    private void Renamed( object sender, RenamedEventArgs args )
    {
        Changed( sender, args );
        if ( IsRelevant( args.OldFullPath ) )
        {
            Interlocked.Exchange( ref _lost, 1 );
            _changes.Writer.TryWrite( true );
        }
    }

    private void Failed( object sender, ErrorEventArgs args )
    {
        if ( sender is FileSystemWatcher watcher && _failures.TryAdd( watcher.Path, 0 ) )
        {
            _changes.Writer.TryWrite( true );
        }
    }

    /// <summary>Directories lost since the last report, each reported once, and whether a reported one is watched again.</summary>
    private WatchHealth Health( )
    {
        var lost = _directories
            .Where( pair => pair.Value.IsLost && _reported.Add( pair.Key ) )
            .Select( pair => pair.Key )
            .ToImmutableArray( );

        var recovered = _reported.Any( IsRecovered );
        _reported.RemoveWhere( IsRecovered );

        return new( lost, recovered );
    }

    private bool IsRecovered( string directory ) => !Of( directory ).IsLost;

    /// <summary>How long the worker waits before it looks again at a lost directory: until its retry or its probation's end; null while none is lost.</summary>
    private TimeSpan? RetryDelay( )
    {
        var due = _directories.Values
            .Select( watch => watch.NextDeadline )
            .Min( );

        if ( due is not { } deadline )
        {
            return null;
        }

        var now = _time.GetTimestamp( );

        return deadline <= now ? TimeSpan.FromMilliseconds( 1 ) : _time.GetElapsedTime( now, deadline );
    }

    private async Task Run( )
    {
        try
        {
            await _publish( Health( ), _stop.Token )
                .ConfigureAwait( false );

            var notification = _changes
                .Reader.WaitToReadAsync( _stop.Token )
                .AsTask( );

            while ( !_stop.IsCancellationRequested )
            {
                using var tickStop = CancellationTokenSource.CreateLinkedTokenSource( _stop.Token );
                var delay = RetryDelay( );
                var tick = delay is { } wait ? Task.Delay( wait, _time, tickStop.Token ) : null;
                var ready = tick is null
                    ? await notification.ConfigureAwait( false )
                    : await Task
                          .WhenAny( notification, tick )
                          .ConfigureAwait( false ) ==
                      notification;

                tickStop.Cancel( );
                if ( ready )
                {
                    if ( !await notification.ConfigureAwait( false ) )
                    {
                        break;
                    }

                    await Task
                        .Delay( Settle, _time, _stop.Token )
                        .ConfigureAwait( false );

                    while ( _changes.Reader.TryRead( out _ ) )
                    {
                    }

                    notification = _changes
                        .Reader.WaitToReadAsync( _stop.Token )
                        .AsTask( );
                }

                Subscribe( );
                await _publish( Health( ), _stop.Token )
                    .ConfigureAwait( false );
            }
        }
        catch ( OperationCanceledException ) when ( _stop.IsCancellationRequested )
        {
        }
    }

    /// <summary>Stops the worker and waits for it, so nothing is published once this completes.</summary>
    public ValueTask DisposeAsync( )
    {
        lock ( _gate )
        {
            return new( _disposal ??= Stop( ) );
        }
    }

    private async Task Stop( )
    {
        _stop.Cancel( );
        _changes.Writer.TryComplete( );
        try
        {
            await _worker.ConfigureAwait( false );
        }
        finally
        {
            DisposeWatchers( );
            _stop.Dispose( );
        }
    }

    private void DisposeWatchers( )
    {
        foreach ( var watch in _directories.Values )
        {
            watch.Watcher?.Dispose( );
        }
    }
}
