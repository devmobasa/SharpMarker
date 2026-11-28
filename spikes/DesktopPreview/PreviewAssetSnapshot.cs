using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Services.Persistence;

namespace SharpMarker.DesktopPreview;

/// <summary>Worker-owned descriptors and unpublished bytes captured together on the owner thread.</summary>
internal sealed class PreviewAssetSnapshot( StoredSession? retained, ImmutableDictionary<AssetId, byte[]> pending ) : IDisposable
{
    private readonly Dictionary<AssetId, ReadOnlyMemory<byte>?> _cache = [];

    internal ReadOnlyMemory<byte>? Read( AssetId id, CancellationToken stop )
    {
        stop.ThrowIfCancellationRequested( );
        if ( _cache.TryGetValue( id, out var cached ) )
        {
            return cached;
        }

        var result = ReadUncached( id, stop );
        _cache[id] = result;

        return result;
    }

    private ReadOnlyMemory<byte>? ReadUncached( AssetId id, CancellationToken stop )
    {
        if ( pending.TryGetValue( id, out var bytes ) )
        {
            return bytes;
        }

        if ( retained is null || !retained.RetainedAssets.TryGetValue( id, out var asset ) )
        {
            return null;
        }

        using var buffer = new MemoryStream( );
        asset.CopyTo( buffer, stop );

        return buffer.ToArray( );
    }

    public void Dispose( )
    {
        retained?.Dispose( );
        pending = ImmutableDictionary<AssetId, byte[]>.Empty;
        _cache.Clear( );
    }
}
