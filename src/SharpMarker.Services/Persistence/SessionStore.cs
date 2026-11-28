using System.Collections.Concurrent;
using SharpMarker.Config.Storage;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;

namespace SharpMarker.Services.Persistence;

/// <summary>
/// One session file: admits each read and write under the path's gate and the root's writer lock, checks revisions, and applies its policy,
/// leaving the root files to <see cref="SessionRootFiles"/> and the image folders to <see cref="SessionAssetFolder"/>.
/// </summary>
public sealed partial class SessionStore : IDisposable
{
    public const int MaximumRetainedAssets = ImageSceneEdits.MaximumRetainedAssets;

    private static readonly ShapeKindRegistry SharedKinds = KindCatalog.Create( );

    /// <summary>What every store of one path shares: the gate its reads and writes take, the snapshot pins and the remembered root facts.</summary>
    private sealed class PathState
    {
        internal readonly object Gate = new( );

        internal readonly ConcurrentDictionary<HashSet<AssetId>, byte> Pins = new( );

        /// <summary>What each root file beside the path held when it was last read or written, by file identity; used under <see cref="Gate"/>.</summary>
        internal readonly Dictionary<FileIdentity, RootFacts> Roots = new( );
    }

    public static StringComparer PathComparer { get; } = OperatingSystem.IsWindows( ) ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    private static readonly ConcurrentDictionary<string, PathState> Paths = new( PathComparer );

    private readonly PathState _state;

    private readonly FileOperations _operations;

    private readonly TimeProvider _time;

    private readonly SessionRootFiles _roots;

    private object Gate => _state.Gate;

    public string Path { get; }

    /// <summary>The names beside the root at <see cref="Path"/>.</summary>
    internal SessionFiles Files { get; }

    /// <summary>The image folders beside the root, with this store's verified images.</summary>
    internal SessionAssetFolder Assets { get; }

    public string DefaultAssetsDir => Files.DefaultAssetsDir;

    public SessionStore( string path, FileOperations? files = null, TimeProvider? time = null, SessionStorePolicy? policy = null ) : this( path,
        static bytes => SessionCodec.Decode( bytes ), files, SharedKinds, time, policy )
    {
    }

    /// <param name="kinds">The kinds that find the images a session holds; each page's are found once for as long as the page lives.</param>
    internal SessionStore( string path, Func<byte[], LoadResult> decode, FileOperations? files = null, ShapeKindRegistry? kinds = null ) : this( path,
        decode, files, kinds ?? SharedKinds, null, null )
    {
    }

    private SessionStore( string path, Func<byte[], LoadResult> decode, FileOperations? files, ShapeKindRegistry kinds, TimeProvider? time,
        SessionStorePolicy? policy )
    {
        ArgumentNullException.ThrowIfNull( decode );

        Path = ResolvePath( path );
        Files = new( Path );
        _state = Paths.GetOrAdd( Path, _ => new( ) );
        _operations = files ?? FileOperations.Durable;
        _time = time ?? TimeProvider.System;
        Policy = policy ?? SessionStorePolicy.Default;
        Assets = new( Files, _operations, kinds, _state.Pins );
        _roots = new( Files, _operations, _state.Roots, decode, kinds );
    }

    /// <summary>What this store's saves write; reading admits files written under any policy.</summary>
    public SessionStorePolicy Policy { get; }

    /// <summary>Test observation after transfer admission encounters the occupied store gate; must not block.</summary>
    internal Action? TransferWaiting { get; set; }

    public void Dispose( )
    {
        lock ( Gate )
        {
            Assets.Forget( );
        }
    }

    public IDisposable ProtectSnapshot( StoredSession snapshot )
    {
        var retained = snapshot.Retain( );

        return new RetainedSnapshotLease( ProtectSnapshot( snapshot.Session ), retained );
    }

    public IDisposable ProtectSnapshot( Session snapshot )
    {
        var ids = Assets.Reachable( snapshot );
        _state.Pins.TryAdd( ids, 0 );

        return new SnapshotLease( this, ids );
    }

    private static bool IsIo( Exception error ) => error is IOException or UnauthorizedAccessException;

    private sealed class TransferAdmission( object gate ) : IDisposable
    {
        public void Dispose( ) => System.Threading.Monitor.Exit( gate );
    }

    private sealed class RetainedSnapshotLease( IDisposable pin, StoredSession snapshot ) : IDisposable
    {
        public void Dispose( )
        {
            snapshot.Dispose( );
            pin.Dispose( );
        }
    }

    private sealed class SnapshotLease( SessionStore store, HashSet<AssetId> ids ) : IDisposable
    {
        public void Dispose( )
        {
            store._state.Pins.TryRemove( ids, out _ );
        }
    }
}
