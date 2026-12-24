using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.App;

/// <summary>
/// The other monitors' frozen desktops. Each monitor's composer reads its own tile; the pixels stay until the freeze ends, as nothing could
/// decode them again, so a composer that drops its copy can always read them once more.
/// </summary>
internal sealed partial class ImageDecodeCoordinator
{
    private readonly Dictionary<AssetId, RasterPixels> _frozenTiles = [];

    /// <summary>A freeze of every monitor installs the other monitors' tiles with the toolbar monitor's pixels, replacing any earlier ones.</summary>
    internal void InstallFrozenTiles( ImmutableArray<FrozenTilePixels> tiles )
    {
        ClearFrozenTiles( );
        if ( !_shown( ) )
        {
            return;
        }

        foreach ( var tile in tiles )
        {
            _frozenTiles[tile.Asset] = tile.Pixels;
            _refresh( tile.Asset );
        }
    }

    /// <summary>The freeze ended, or another replaced it: its tiles' pixels go.</summary>
    internal void ClearFrozenTiles( ) => _frozenTiles.Clear( );

    /// <summary>The pixels of a frozen tile, for the monitor the toolbar has moved to; none once the freeze has ended.</summary>
    internal RasterPixels? FrozenTilePixels( AssetId asset ) => TryReadTile( asset, out var pixels ) ? pixels : null;

    /// <summary>The pixels of a frozen tile, which are never pending: they arrived with the freeze.</summary>
    private bool TryReadTile( AssetId asset, out RasterPixels pixels ) => _frozenTiles.TryGetValue( asset, out pixels );
}
