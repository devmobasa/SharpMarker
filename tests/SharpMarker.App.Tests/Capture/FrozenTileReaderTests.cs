using System.Collections.Immutable;
using SharpMarker.App;
using SharpMarker.Domain;
using SharpMarker.Services.Capture;
using SharpMarker.Services.Persistence;

namespace SharpMarker.App.Tests;

/// <summary>
/// A worker that renders over a freeze of every monitor, as an export or an annotated capture does, reads the neighbouring monitors' tiles,
/// so a blur across the seam samples their pixels as the overlay's does, rather than a missing image.
/// </summary>
public sealed class FrozenTileReaderTests
{
    private static readonly RasterPixels Shown = new( 2, 1, new byte[] { 255, 0, 0, 255, 0, 255, 0, 255 } );

    private static readonly RasterPixels Neighbour = new( 1, 1, new byte[] { 0, 0, 255, 255 } );

    [Fact]
    public void AWorkerReadsANeighbouringMonitorsTileAsItsPng( )
    {
        using var encoder = new FrozenPngs( );
        var tiles = ImmutableDictionary<AssetId, RasterPixels>.Empty
            .Add( Id( 'a' ), Shown )
            .Add( Id( 'b' ), Neighbour );

        var desktop = new FrozenDesktop( Id( 'a' ), ReadOnlyMemory<byte>.Empty, Shown, encoder ) { Tiles = tiles };
        using var snapshot = new StoredSession( Session.Create( ), 0, "Fresh.assets", DateTimeOffset.UtcNow );

        var read = SnapshotAssets.Reader( snapshot, desktop, new Dictionary<AssetId, byte[]>( ), TestContext.Current.CancellationToken );
        var png = read( Id( 'b' ) );

        Assert.NotNull( png );
        Assert.Equal( Neighbour.Bgra.ToArray( ), CapturePixels.Decode( png.Value.ToArray( ) )!.Value.Bgra.ToArray( ) );
        Assert.NotNull( read( Id( 'a' ) ) );
        Assert.Null( read( Id( 'c' ) ) );
    }

    private static AssetId Id( char digit ) => new( new string( digit, 64 ) );
}
