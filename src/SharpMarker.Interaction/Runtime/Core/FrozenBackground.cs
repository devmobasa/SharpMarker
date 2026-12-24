using System.Collections.Immutable;
using SharpMarker.Domain;

namespace SharpMarker.Interaction.Runtime.Core;

/// <summary>
/// A frozen desktop: the toolbar monitor's pixels, and with several monitors every monitor's <see cref="Tiles"/>, taken while the overlay
/// was hidden on all of them, so each monitor shows and blurs its own desktop, and the freeze follows the toolbar between them.
/// </summary>
public sealed record FrozenBackground( AssetId Asset, bool Verified )
{
    /// <summary>The native dimensions of the raster saved for this monitor.</summary>
    public Size2? PixelSize { get; init; }

    /// <summary>
    /// Every monitor's frozen desktop, one per monitor and the toolbar monitor's among them, under its own asset; none on one monitor or for
    /// a zoom, which magnifies one monitor.
    /// </summary>
    public ImmutableArray<FrozenTile> Tiles { get; init; } = [];

    /// <summary>
    /// This freeze as the monitor at <paramref name="place"/> shows it once the toolbar has moved there: that monitor's own tile is the frozen
    /// desktop, and every tile stays; none when that monitor has no tile, or no longer stands where it was frozen.
    /// </summary>
    public FrozenBackground? MovedTo( MonitorPlace place ) => TileFor( place.Output, place.Area );

    /// <summary>
    /// The frozen desktop of the monitor <paramref name="output"/>, while it still stands at <paramref name="area"/> in the desktop layout,
    /// as when it was taken; a monitor that has moved or changed size shows its live desktop instead of pixels that no longer fit it. Every
    /// tile stays, so a blur near the monitor's edge samples its neighbours' pixels too.
    /// </summary>
    public FrozenBackground? TileFor( string? output, Rect2 area )
    {
        foreach ( var tile in Tiles )
        {
            if ( tile.Output == output && tile.Area == area )
            {
                return this with { Asset = tile.Asset, Verified = tile.Verified, PixelSize = tile.PixelSize };
            }
        }

        return null;
    }

    /// <summary>The tile this frozen desktop shows, among every monitor's; none on one monitor or for a zoom.</summary>
    public FrozenTile? Shown => Tiles.FirstOrDefault( tile => tile.Asset == Asset );
}

/// <summary>
/// Another monitor's frozen desktop: its output's name, the asset of its pixels, whether they were read exactly, and where that monitor
/// stood in the desktop layout, in logical pixels, when they were.
/// </summary>
public sealed record FrozenTile( string Output, AssetId Asset, bool Verified, Rect2 Area )
{
    public Size2? PixelSize { get; init; }
}

/// <summary>Where a monitor stands in the desktop layout, in logical pixels, under its output's name, as a freeze's tiles record it.</summary>
public readonly record struct MonitorPlace( string Output, Rect2 Area );

/// <summary>A frozen tile's pixels, installed with the freeze for the composer of that tile's monitor.</summary>
public sealed record FrozenTilePixels( AssetId Asset, RasterPixels Pixels );
