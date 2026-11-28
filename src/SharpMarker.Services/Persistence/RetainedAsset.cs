using System.Buffers;
using System.Security.Cryptography;
using Microsoft.Win32.SafeHandles;
using SharpMarker.Config.Storage;
using SharpMarker.Domain;
using SharpMarker.Services.Wire;

namespace SharpMarker.Services.Persistence;

/// <summary>
/// Snapshot-owned asset content. Durable content keeps an open read-only descriptor, so unlink/GC in another
/// process cannot destroy a live snapshot. Only unpublished content occupies a managed payload buffer.
/// Each stored session and store cache owns counted leases; disposal closes the last descriptor immediately.
/// Finalization is a fallback for abandoned owners, not the normal release path.
/// </summary>
public sealed class RetainedAsset : IDisposable
{
    private static readonly object RegistryGate = new( );

    private static readonly Dictionary<(AssetId, FileIdentity), WeakReference<Content>> Registry = new( );

    private Content? _content;

    public AssetId Id { get; }

    internal FileIdentity? Identity => _content?.Identity;

    private sealed class Content( AssetId id, byte[]? bytes, SafeFileHandle? handle, FileIdentity? identity )
    {
        internal readonly AssetId Id = id;

        internal readonly byte[]? Bytes = bytes;

        internal readonly SafeFileHandle? Handle = handle;

        internal readonly FileIdentity? Identity = identity;

        internal int References = 1;

        internal bool Acquire( )
        {
            var current = Volatile.Read( ref References );
            while ( current > 0 )
            {
                var observed = Interlocked.CompareExchange( ref References, current + 1, current );
                if ( observed == current )
                {
                    return true;
                }

                current = observed;
            }

            return false;
        }
    }

    private RetainedAsset( Content content )
    {
        Id = content.Id;
        _content = content;
    }

    internal RetainedAsset Retain( )
    {
        var content = _content;
        ObjectDisposedException.ThrowIf( content is null || !content.Acquire( ), this );

        return new( content );
    }

    public void Dispose( )
    {
        var content = Interlocked.Exchange( ref _content, null );
        if ( content is not null && Interlocked.Decrement( ref content.References ) == 0 )
        {
            if ( content.Identity is { } identity )
            {
                lock ( RegistryGate )
                {
                    var key = (content.Id, identity);
                    if ( Registry.TryGetValue( key, out var entry ) && entry.TryGetTarget( out var existing ) && ReferenceEquals( existing, content ) )
                    {
                        Registry.Remove( key );
                    }
                }
            }

            content.Handle?.Dispose( );
        }

        GC.SuppressFinalize( this );
    }

    ~RetainedAsset( ) => Dispose( );

    /// <summary>
    /// Unpublished content from <paramref name="bytes"/>: an array admission already hashed as this image is kept as it is; any other is copied,
    /// so the caller cannot change it, and hashed.
    /// </summary>
    internal static RetainedAsset? FromBytes( AssetInfo info, byte[] bytes )
    {
        if ( AdmittedImages.Holds( bytes, info.Id ) )
        {
            return bytes.LongLength == info.Bytes ? new( new Content( info.Id, bytes, null, null ) ) : null;
        }

        var owned = bytes.ToArray( );

        return owned.LongLength == info.Bytes && WireHash.Of( owned ) == info.Id.Sha256Hex ? new( new Content( info.Id, owned, null, null ) ) : null;
    }

    internal static RetainedAsset? Open( string path, AssetInfo info, bool verify = true )
    {
        var known = NativeFiles.Identity( path );
        if ( known is { CanTrust: true } stable && stable.Size == ( ulong ) info.Bytes )
        {
            lock ( RegistryGate )
            {
                if ( Registry.TryGetValue( (info.Id, stable), out var entry ) && entry.TryGetTarget( out var shared ) && shared.Acquire( ) )
                {
                    return new( shared );
                }
            }
        }

        var handle = NativeFiles.OpenRegular( path );
        try
        {
            var identity = NativeFiles.Identity( handle );
            if ( identity is null || identity.Value.Size != ( ulong ) info.Bytes )
            {
                return null;
            }

            if ( verify && !ReadAdmitted( handle, info.Bytes, info.Id.Sha256Hex, null, CancellationToken.None ) )
            {
                return null;
            }

            if ( NativeFiles.Identity( handle ) != identity || NativeFiles.Identity( path ) != identity )
            {
                return null;
            }

            lock ( RegistryGate )
            {
                var key = (info.Id, identity.Value);
                if ( Registry.TryGetValue( key, out var entry ) && entry.TryGetTarget( out var shared ) && shared.Acquire( ) )
                {
                    return new( shared );
                }

                foreach ( var stale in Registry
                             .Keys.Where( key => !Registry[key]
                                                     .TryGetTarget( out var target ) ||
                                                 Volatile.Read( ref target.References ) == 0 )
                             .ToArray( ) )
                {
                    Registry.Remove( stale );
                }

                if ( Registry.Count >= 512 )
                {
                    throw new AssetCapacityException( );
                }

                var content = new Content( info.Id, null, handle, identity.Value );
                Registry[key] = new( content );
                handle = null!;

                return new( content );
            }
        }
        finally
        {
            handle?.Dispose( );
        }
    }

    internal bool Matches( string path ) => Identity is { CanTrust: true } identity && NativeFiles.Identity( path ) == identity;

    public void CopyTo( Stream destination ) => CopyTo( destination, CancellationToken.None );

    public void CopyTo( Stream destination, CancellationToken stop )
    {
        stop.ThrowIfCancellationRequested( );
        using var lease = Retain( );
        var content = lease._content!;
        if ( content.Bytes is not null )
        {
            for ( var offset = 0; offset < content.Bytes.Length; offset += 65536 )
            {
                stop.ThrowIfCancellationRequested( );
                destination.Write( content.Bytes, offset, Math.Min( 65536, content.Bytes.Length - offset ) );
            }

            return;
        }

        if ( !ReadAdmitted( content.Handle!, ( long ) content.Identity!.Value.Size, Id.Sha256Hex, destination, stop ) )
        {
            throw new IOException( "Retained asset content changed." );
        }
    }

    /// <summary>
    /// Reads the admitted <paramref name="size"/> bytes of the descriptor into the hash, and into <paramref name="destination"/> when
    /// there is one. It never reads past that size: a file that has since grown, shrunk or changed fails after at most that many
    /// bytes, so a file extended behind a retained descriptor cannot make a caller copy or allocate more than was admitted.
    /// </summary>
    private static bool ReadAdmitted( SafeFileHandle handle, long size, string? sha256, Stream? destination, CancellationToken stop )
    {
        using var hash = IncrementalHash.CreateHash( HashAlgorithmName.SHA256 );
        var buffer = ArrayPool<byte>.Shared.Rent( 64 * 1024 );
        try
        {
            long offset = 0;
            while ( offset < size )
            {
                stop.ThrowIfCancellationRequested( );
                var read = NativeFiles.ReadAt( handle, buffer.AsSpan( 0, ( int ) Math.Min( buffer.Length, size - offset ) ), offset );
                if ( read == 0 )
                {
                    return false;
                }

                destination?.Write( buffer, 0, read );
                hash.AppendData( buffer, 0, read );
                offset += read;
            }

            // One byte past the admitted size means the file grew after admission.
            return NativeFiles.ReadAt( handle, buffer.AsSpan( 0, 1 ), size ) == 0 && Convert.ToHexStringLower( hash.GetHashAndReset( ) ) == sha256;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return( buffer );
        }
    }
}

internal sealed class AssetCapacityException : Exception;
