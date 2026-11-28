using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Services.Capture;

namespace SharpMarker.DesktopPreview;

/// <summary>Worker-local encoded frozen pixels and retained drawing assets, captured before picker cleanup releases the freeze.</summary>
internal sealed class PreviewCaptureAssets( PreviewAssetSnapshot assets, ImmutableDictionary<AssetId, RasterPixels> pixels,
    ImmutableDictionary<AssetId, ReadOnlyMemory<byte>> pngs ) : IDisposable
{
    private readonly Dictionary<AssetId, ReadOnlyMemory<byte>> _encoded = [];

    private readonly Dictionary<AssetId, RasterPixels> _decoded = [];

    internal RasterPixels? Pixels( AssetId id, CancellationToken stop )
    {
        stop.ThrowIfCancellationRequested( );
        if ( pixels.TryGetValue( id, out var raw ) || _decoded.TryGetValue( id, out raw ) )
        {
            return raw;
        }

        if ( pngs.TryGetValue( id, out var png ) && CapturePixels.Decode( png.ToArray( ) ) is { } decoded )
        {
            stop.ThrowIfCancellationRequested( );
            _decoded.Add( id, decoded );

            return decoded;
        }

        return null;
    }

    internal ReadOnlyMemory<byte>? Read( AssetId id, CancellationToken stop )
    {
        stop.ThrowIfCancellationRequested( );
        if ( pngs.TryGetValue( id, out var png ) || _encoded.TryGetValue( id, out png ) )
        {
            return png;
        }

        if ( pixels.TryGetValue( id, out var raw ) && CapturePixels.Png( raw ) is { } bytes )
        {
            _encoded.Add( id, bytes );

            return bytes;
        }

        return assets.Read( id, stop );
    }

    public void Dispose( )
    {
        assets.Dispose( );
        pixels = ImmutableDictionary<AssetId, RasterPixels>.Empty;
        pngs = ImmutableDictionary<AssetId, ReadOnlyMemory<byte>>.Empty;
        _encoded.Clear( );
        _decoded.Clear( );
    }
}
