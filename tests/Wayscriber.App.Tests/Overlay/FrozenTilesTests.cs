using Wayscriber.App;
using Wayscriber.Domain;
using Wayscriber.Services.Capture;

namespace Wayscriber.App.Tests;

/// <summary>A freeze of every monitor: a tile per other monitor, at the place it was read, and exact only where every read was.</summary>
public sealed class FrozenTilesTests
{
    private static readonly RasterPixels Pixels = new( 1, 1, new byte[] { 0, 0, 0, 255 } );

    private static readonly SceneId Scene = new( Guid.NewGuid( ) );

    private static DirectCaptureResult Read( string name, bool verified = true ) =>
        new( Pixels, verified, null, Output: new CaptureGeometry( name, 1920, 0, 1920, 1080, 3840, 2160 ) );

    [Fact]
    public void EachOtherMonitorBecomesATileWithItsPixelsAtThePlaceItWasRead( )
    {
        var captured = new ZoomCaptureResult( null, true, null, Pixels ) { Tiles = [Read( "DP-2" )] };

        var frozen = FrozenTiles.Raw( Scene, Pixels, captured );

        var tile = Assert.Single( frozen.Background.Tiles );
        Assert.Equal( ("DP-2", new Rect2( 1920, 0, 3840, 1080 ), true), (tile.Output, tile.Area, tile.Verified) );
        Assert.Equal( tile.Asset, Assert.Single( frozen.TilePixels ).Asset );
        Assert.NotEqual( frozen.Background.Asset, tile.Asset );
        Assert.True( frozen.Background.Verified );
    }

    /// <summary>A freeze of every monitor is a tile on the toolbar's monitor too, under the background's own asset, so it can follow the toolbar.</summary>
    [Fact]
    public void AFreezeOfEveryMonitorRecordsTheToolbarsMonitorAsATileToo( )
    {
        var toolbar = new CaptureGeometry( "DP-1", 0, 0, 1920, 1080, 3840, 2160 );
        var captured = new ZoomCaptureResult( null, true, null, Pixels ) { Tiles = [Read( "DP-2" )], Geometry = toolbar };

        var frozen = FrozenTiles.Raw( Scene, Pixels, captured, everyMonitor: true );
        var zoom = FrozenTiles.Raw( Scene, Pixels, captured );

        var own = frozen.Background.Tiles[0];
        Assert.Equal( ("DP-1", new Rect2( 0, 0, 1920, 1080 ), frozen.Background.Asset), (own.Output, own.Area, own.Asset) );
        Assert.Equal( ["DP-1", "DP-2"], frozen.Background.Tiles.Select( tile => tile.Output ) );
        Assert.Contains( frozen.TilePixels, tile => tile.Asset == frozen.Background.Asset );
        Assert.Equal( ["DP-2"], zoom.Background.Tiles.Select( tile => tile.Output ) );
    }

    /// <summary>
    /// The toolbar's monitor froze on its own before a blur froze every monitor: it keeps its frozen pixels and their asset, not the read just
    /// made of it.
    /// </summary>
    [Fact]
    public void AMonitorFrozenOnItsOwnKeepsItsPixelsInAFreezeOfEveryMonitor( )
    {
        var toolbar = new CaptureGeometry( "DP-1", 0, 0, 1920, 1080, 3840, 2160 );
        var captured = new ZoomCaptureResult( null, true, null, Pixels ) { Tiles = [Read( "DP-2" )], Geometry = toolbar };
        var kept = new FrozenPixels( new( new string( 'c', 64 ) ), new( 1, 1, new byte[] { 9, 9, 9, 255 } ) );

        var frozen = FrozenTiles.Raw( Scene, Pixels, captured, everyMonitor: true, kept );

        Assert.Equal( kept.Asset, frozen.Background.Asset );
        Assert.Equal( kept.Asset, frozen.Background.Tiles[0].Asset );
        Assert.Equal( kept.Pixels, frozen.Pixels );
        Assert.Equal( kept.Pixels, frozen.TilePixels.Single( tile => tile.Asset == kept.Asset ).Pixels );
    }

    [Fact]
    public void AnInexactTileLeavesTheWholeFreezeInexact( )
    {
        var captured = new ZoomCaptureResult( null, true, null, Pixels ) { Tiles = [Read( "DP-2", verified: false )] };

        Assert.False( FrozenTiles.IsEveryReadExact( captured ) );
        Assert.False( FrozenTiles.Raw( Scene, Pixels, captured ).Background.Verified );
    }

    [Fact]
    public void AMonitorThatCouldNotBeReadFailsTheFreezeWithItsReason( )
    {
        var failed = new DirectCaptureResult( null, false, new DiagnosticWorkerNotice( "DP-2 failed" ) );
        var captured = new ZoomCaptureResult( null, true, null, Pixels ) { Tiles = [failed] };

        Assert.Equal( "DP-2 failed", FrozenTiles.Failure( captured, asked: 1 )?.Format( UiText.English ) );
        Assert.Null( FrozenTiles.Failure( captured with { Tiles = [Read( "DP-2" )] }, asked: 1 ) );
        Assert.Null( FrozenTiles.Failure( captured with { Tiles = [] }, asked: 0 ) );
        Assert.NotNull( FrozenTiles.Failure( captured with { Tiles = [] }, asked: 1 ) );
    }

    [Fact]
    public void RawFreezePreservesPortalLowerResolutionFlag( )
    {
        var captured = new ZoomCaptureResult( null, false, null, Pixels ) { LowerResolution = true };

        var frozen = FrozenTiles.Raw( Scene, Pixels, captured );

        Assert.True( frozen.LowerResolution );
        Assert.False( frozen.Background.Verified );
        Assert.True( frozen.Png.IsEmpty );
        Assert.Equal( Pixels, frozen.Pixels );
    }
}
