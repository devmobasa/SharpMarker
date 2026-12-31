using System.Security.Cryptography;
using Wayscriber.Domain;
using Wayscriber.Interaction.Canvas;
using Wayscriber.Interaction.Operations;
using Wayscriber.Interaction.Runtime.Core;
using Wayscriber.Services.Capture;

namespace Wayscriber.App;

/// <summary>
/// A freeze of every monitor taking part: the toolbar monitor's raw pixels and a tile for each other monitor, each with where that monitor
/// stood in the desktop layout when it was read, so it shows only while it still stands there.
/// </summary>
internal static class FrozenTiles
{
    /// <summary>
    /// A frozen asset never enters the session, so its id only has to be unique: hashing 33 MB at 4K cost 20 ms while the overlay was hidden.
    /// </summary>
    private const int AssetIdBytes = 32;

    /// <summary>Every read was exact: the toolbar monitor's and each tile's, as a redaction needs where it blurs.</summary>
    internal static bool IsEveryReadExact( ZoomCaptureResult captured ) => captured.Verified && captured.Tiles.All( tile => tile.Verified );

    /// <summary>
    /// Why a freeze of every monitor fails although the toolbar's monitor was read: another monitor could not be read, or was read without
    /// its place in the layout. None for a freeze of one monitor.
    /// </summary>
    internal static WorkerNotice? Failure( ZoomCaptureResult captured, int asked )
    {
        if ( asked == 0 || captured.Pixels is null )
        {
            return null;
        }

        if ( captured.Tiles.Length != asked )
        {
            return new FixedWorkerNotice( WorkerNoticeId.DesktopCaptureFailed );
        }

        foreach ( var tile in captured.Tiles )
        {
            if ( tile is not { Pixels: not null, Output.Name: not null } )
            {
                return tile.Failure ?? new FixedWorkerNotice( WorkerNoticeId.DesktopCaptureFailed );
            }
        }

        return null;
    }

    /// <summary>
    /// The result of a freeze from raw pixels. They need no codec, so the first frame shown after the freeze draws them; their PNG encodes
    /// after that. The tiles stay raw for as long as the freeze lasts, and the freeze is exact only where every read was.
    /// </summary>
    /// <param name="everyMonitor">
    /// The freeze is of every monitor: the toolbar monitor's pixels are a tile too, under the background's own asset, so the freeze can
    /// follow the toolbar away and back.
    /// </param>
    /// <param name="kept">
    /// The toolbar monitor's pixels as it froze on its own: they stay, under their asset, in place of the read just made of that monitor.
    /// </param>
    internal static FrozenCaptured Raw( SceneId scene, RasterPixels pixels, ZoomCaptureResult captured, bool everyMonitor = false, FrozenPixels? kept = null )
    {
        var asset = kept?.Asset ?? NewAsset( );
        var own = kept?.Pixels ?? pixels;
        var tiles = captured
            .Tiles.Select( read => Tile( read, NewAsset( ) ) )
            .ToList( );

        if ( everyMonitor && captured.Geometry is { Name: not null } geometry )
        {
            tiles.Insert( 0, Tile( new( own, captured.Verified, null, Output: geometry ), asset ) );
        }

        var background = new FrozenBackground( asset, IsEveryReadExact( captured ) ) { Tiles = [.. tiles.Select( tile => tile.Tile )] };

        return new( scene, background, ReadOnlyMemory<byte>.Empty, own )
        {
            TilePixels = [.. tiles.Select( tile => tile.Pixels )],
            LowerResolution = captured.LowerResolution
        };
    }

    /// <summary>One monitor's read as a tile: its pixels under <paramref name="asset"/>, and its output's name and place as it was read.</summary>
    private static (FrozenTile Tile, FrozenTilePixels Pixels) Tile( DirectCaptureResult read, AssetId asset )
    {
        var output = read.Output!.Value;
        var area = new Rect2( output.X, output.Y, output.X + output.LogicalWidth, output.Y + output.LogicalHeight );

        var pixels = read.Pixels!.Value;
        var tile = new FrozenTile( output.Name!, asset, read.Verified, area ) { PixelSize = new( pixels.Width, pixels.Height ) };

        return (tile, new( asset, pixels ));
    }

    private static AssetId NewAsset( ) => new( Convert.ToHexStringLower( RandomNumberGenerator.GetBytes( AssetIdBytes ) ) );
}

/// <summary>A monitor's frozen pixels under the asset they are shown by.</summary>
internal sealed record FrozenPixels( AssetId Asset, RasterPixels Pixels );
