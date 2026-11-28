using System.Collections.Immutable;
using System.Reflection;
using SharpMarker.Domain;
using SharpMarker.Services.Capture;
using SkiaSharp;

namespace SharpMarker.App.Tests;

public sealed partial class FreezeAcquisitionTests
{
    /// <summary>
    /// The toolbar moving between monitors of a freeze of every monitor re-points the frozen desktop that screenshots, region picks and text
    /// recognition read to the arriving monitor's own pixels, of its own size, and back again; every tile stays with it for a blur across a seam.
    /// </summary>
    [Fact]
    public void AMoveBetweenFrozenMonitorsHandsCapturesTheArrivingMonitorsPixels( )
    {
        using var fixture = new FreezeFixture( );
        var first = Solid( 4, 3, SKColors.Red );
        var second = Solid( 6, 2, SKColors.Lime );
        var firstAsset = new AssetId( new string( 'a', 64 ) );
        var secondAsset = new AssetId( new string( 'b', 64 ) );
        fixture.Effect( new InstallFrozenAsset( firstAsset, ReadOnlyMemory<byte>.Empty, first )
        {
            Tiles = [new( firstAsset, first ), new( secondAsset, second )]
        } );

        fixture.Effect( new SwitchFrozenDesktop( secondAsset ) );
        Assert.Equal( (6, 2, SKColors.Lime), Shown( fixture ) );
        Assert.Equal( [firstAsset, secondAsset], fixture
            .FrozenTileAssets( )
            .OrderBy( asset => asset.Sha256Hex ) );

        fixture.Effect( new SwitchFrozenDesktop( firstAsset ) );
        Assert.Equal( (4, 3, SKColors.Red), Shown( fixture ) );
    }

    /// <summary>
    /// A region picked over a freeze of every monitor is cropped from a view that keeps the other monitors' tiles, so a blur across a seam
    /// samples them; a region picked on a freeze of its own keeps none.
    /// </summary>
    [Fact]
    public void ARegionPickedOverAFreezeOfEveryMonitorKeepsItsTiles( )
    {
        using var fixture = new FreezeFixture( );
        var asset = new AssetId( new string( 'a', 64 ) );
        ImmutableArray<FrozenTile> tiles =
        [
            new( "DP-1", asset, true, new( 0, 0, 100, 100 ) ),
            new( "DP-2", new( new string( 'b', 64 ) ), true, new( 100, 0, 200, 100 ) )
        ];

        fixture.Show( fixture.Controller.State.Viewport with { Frozen = new FrozenBackground( asset, true ) { Tiles = tiles } } );

        Assert.Equal( tiles, fixture
            .RegionSourceView( asset )
            .Frozen?.Tiles );
        Assert.Empty( fixture
            .RegionSourceView( new( new string( 'c', 64 ) ) )
            .Frozen!.Tiles );
    }

    /// <summary>
    /// A blur on a live monitor freezes every monitor while the toolbar's, frozen on its own, keeps the pixels it froze with. When they
    /// can no longer be had, as when that freeze has gone or its PNG cannot be decoded, the freeze fails rather than take the present.
    /// </summary>
    [Fact]
    public void AFreezeOfEveryMonitorKeepsTheFrozenMonitorsPixelsOrFails( )
    {
        using var encoder = new FrozenPngs( );
        var asset = new AssetId( new string( 'a', 64 ) );
        var kept = Solid( 2, 2, SKColors.Red );
        var fresh = Solid( 2, 2, SKColors.Lime );
        var request = new CaptureBackground( new( 1 ), new( Guid.NewGuid( ) ) ) { Redaction = true, EveryMonitor = true, KeptAsset = asset };
        var captured = new ZoomCaptureResult( null, true, null, fresh );

        var held = Raw( request, fresh, captured, new FrozenDesktop( asset, ReadOnlyMemory<byte>.Empty, kept, encoder ) );
        var unreadable = Raw( request, fresh, captured, new FrozenDesktop( asset, new byte[] { 1, 2, 3 }, null, encoder ) );
        var gone = Raw( request, fresh, captured, null );

        Assert.True( held.TryGetValue( out var frozen ) );
        Assert.Equal( asset, frozen.Background.Asset );
        Assert.Equal( (kept.Width, kept.Height), (frozen.Pixels?.Width, frozen.Pixels?.Height) );
        Assert.Equal( kept.Bgra.ToArray( ), frozen.Pixels?.Bgra.ToArray( ) );
        Assert.NotNull( unreadable.Failure );
        Assert.NotNull( gone.Failure );
    }

    /// <summary>The application's own result for a raw freeze, keeping <paramref name="kept"/> where the request names its asset.</summary>
    private static OperationCompletion<FrozenCaptured> Raw( CaptureBackground request, RasterPixels pixels, ZoomCaptureResult captured, FrozenDesktop? kept )
    {
        var method = typeof( CaptureCoordinator ).GetMethod( "Raw", BindingFlags.Static | BindingFlags.NonPublic );
        Assert.NotNull( method );

        return ( OperationCompletion<FrozenCaptured> ) method.Invoke( null, [request, pixels, captured, kept, TestContext.Current.CancellationToken] )!;
    }

    /// <summary>The frozen desktop the application now hands captures, as its size and its first pixel.</summary>
    private static (int Width, int Height, SKColor Color) Shown( FreezeFixture fixture )
    {
        using var image = SKBitmap.Decode( Assert
            .NotNull( fixture.FrozenPng( ) )
            .ToArray( ) );

        return (image.Width, image.Height, image.GetPixel( 0, 0 ));
    }

    /// <summary>Opaque pixels of one colour, as a direct capture gives them.</summary>
    private static RasterPixels Solid( int width, int height, SKColor color )
    {
        var bytes = new byte[width * height * 4];
        for ( var index = 0; index < bytes.Length; index += 4 )
        {
            (bytes[index], bytes[index + 1], bytes[index + 2], bytes[index + 3]) = (color.Blue, color.Green, color.Red, byte.MaxValue);
        }

        return new( width, height, bytes );
    }
}
