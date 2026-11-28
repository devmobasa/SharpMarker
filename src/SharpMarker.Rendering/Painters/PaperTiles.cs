using SharpMarker.Domain;
using SkiaSharp;

namespace SharpMarker.Rendering.Painters;

/// <summary>
/// The tiles of dense paper one painter repeats, kept so that repainting a little damage over a board repeats the tile made before instead
/// of drawing a new one. Its key includes the paper, ink, opaque dot board colour and device pixel size, so a board or scale that changes
/// asks for another. The two most recent are kept, as the screen and a redaction's backdrop at its own scale may each want
/// one; at most 4 MiB each. Owner thread only: banded painting on workers makes its own tiles.
/// </summary>
internal sealed class PaperTiles : IDisposable
{
    /// <param name="Width">The ink's stroke width, in board units, which follows the scale for lines.</param>
    /// <param name="Size">How far the tile spans, in board units.</param>
    internal readonly record struct Key( PaperKind Kind, double Spacing, SKColor Ink, float Width, (double X, double Y) Size, SKSizeI Pixels, SKColor? Ground );

    private (Key Key, SKImage Tile)? _recent;

    private (Key Key, SKImage Tile)? _older;

    /// <summary>The tile kept for this key, or none.</summary>
    internal SKImage? Find( Key key )
    {
        if ( _recent is { } recent && recent.Key == key )
        {
            return recent.Tile;
        }

        if ( _older is { } older && older.Key == key )
        {
            (_recent, _older) = (_older, _recent);

            return older.Tile;
        }

        return null;
    }

    /// <summary>Keeps a tile just made, which this takes over, in place of the older of the two kept.</summary>
    internal void Keep( Key key, SKImage tile )
    {
        _older?.Tile.Dispose( );
        _older = _recent;
        _recent = (key, tile);
    }

    public void Dispose( )
    {
        _recent?.Tile.Dispose( );
        _older?.Tile.Dispose( );
        _recent = null;
        _older = null;
    }
}
