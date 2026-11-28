using System.Collections.Immutable;
using System.Security.Cryptography;
using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Rendering;
using SharpMarker.Services.Capture;

namespace SharpMarker.App;

internal sealed partial class CaptureCoordinator
{
    private FrozenDesktop? _frozenAsset;

    private readonly FrozenPngs _frozenPngs = new( );

    /// <summary>The renderer's asset reader: the frozen desktop's PNG, or the session's asset.</summary>
    internal ReadOnlyMemory<byte>? ReadRenderAsset( AssetId id ) => _frozenAsset is { } frozen && frozen.Id == id
        ? frozen.Png( CancellationToken.None )
        : _persistence.ReadAsset( id );

    /// <summary>
    /// The toolbar moved to another monitor of a freeze of every monitor: screenshots, region picks and text recognition read that monitor's
    /// tile from now on, its PNG encoded from the tile's pixels as a raw freeze's is.
    /// </summary>
    private void SwitchFrozenDesktop( AssetId asset )
    {
        var tiles = _frozenAsset?.Tiles ?? ImmutableDictionary<AssetId, RasterPixels>.Empty;
        _frozenAsset?.Retire( );
        _frozenAsset = null;
        if ( _imageDecodes.FrozenTilePixels( asset ) is { } pixels )
        {
            _frozenAsset = new( asset, ReadOnlyMemory<byte>.Empty, pixels, _frozenPngs ) { Tiles = tiles };
        }
    }

    private static ImmutableDictionary<AssetId, RasterPixels> TilesOf( ImmutableArray<FrozenTilePixels> tiles ) =>
        tiles.ToImmutableDictionary( tile => tile.Asset, tile => tile.Pixels );

    /// <summary>The frozen pixels stay in memory for this showing; neither the zoom's nor a redaction's enter the session.</summary>
    private void FreezeDesktop( CaptureBackground request )
    {
        var config = _host.Config.Capture;

        // Every other monitor taking part freezes with the toolbar's, into a tile of its own.
        IReadOnlyList<string> tiles = request.EveryMonitor ? Overlay?.MonitorsElsewhere ?? [] : [];

        // The toolbar's monitor froze on its own before: it keeps the moment it froze at, not the present the read finds.
        var kept = request.KeptAsset is { } asset ? HeldFrozen( asset ) : null;
        var direct = DirectCapture( );
        var portalLayout = PortalLayout.Reader( _completions );

        async Task<OperationCompletion<FrozenCaptured>> Work( CancellationToken stop )
        {
            // Redaction can use only verified pixels, so it never asks the portal, whose answer it would have to throw away.
            var captured = await new ZoomCaptureService( direct: direct, portalLayout: portalLayout, logger: _logger )
                .CaptureAsync( stop, config.AllowPortalFallback, Acquisition( request.Operation ), request is { RequireVerified: true } or { Redaction: true },
                    tiles )
                .ConfigureAwait( false );

            if ( request.Redaction && !FrozenTiles.IsEveryReadExact( captured ) )
            {
                return new OperationFailure( WorkerNoticeId.DesktopCaptureMismatch );
            }

            if ( captured is { Png: null, Pixels: null } )
            {
                return new OperationFailure( captured.Failure ?? new FixedWorkerNotice( WorkerNoticeId.DesktopCaptureFailed ) );
            }

            if ( FrozenTiles.Failure( captured, tiles.Count ) is { } failure )
            {
                return new OperationFailure( failure );
            }

            if ( captured.Pixels is not { } pixels )
            {
                return request.KeptAsset is null ? Frozen( request.Scene, captured.Png!, captured.Verified, stop, captured.LowerResolution ) : KeptMissing( );
            }

            return Raw( request, pixels, captured, kept, stop );
        }

        BeginAcquisition( request, Work );
    }

    /// <summary>
    /// The result of a freeze from raw pixels. A monitor that froze on its own keeps the pixels it froze with; when they can no longer be
    /// had, the freeze of every monitor fails rather than show that monitor's present as the moment it froze at.
    /// </summary>
    private static OperationCompletion<FrozenCaptured> Raw( CaptureBackground request, RasterPixels pixels, ZoomCaptureResult captured, FrozenDesktop? kept,
        CancellationToken stop )
    {
        if ( request.KeptAsset is null )
        {
            return FrozenTiles.Raw( request.Scene, pixels, captured, request.EveryMonitor );
        }

        var own = kept?.Pixels( stop );
        if ( kept is null || own is null )
        {
            return KeptMissing( );
        }

        return FrozenTiles.Raw( request.Scene, pixels, captured, request.EveryMonitor, new( kept.Id, own.Value ) );
    }

    /// <summary>The pixels a monitor froze with on its own are gone, or came without the reads they join.</summary>
    private static OperationFailure KeptMissing( ) => new( WorkerNoticeId.DesktopCaptureFailed );

    /// <summary>A freeze waits this long for the shared codec before failing without installing incomplete pixels.</summary>
    private static readonly TimeSpan FrozenDecodeWait = TimeSpan.FromMilliseconds( 250 );

    /// <summary>
    /// Decodes the cropped portal PNG before the overlay returns. A busy codec or unreadable image fails the freeze.
    /// </summary>
    private OperationCompletion<FrozenCaptured> Frozen( SceneId scene, byte[] png, bool verified, CancellationToken stop, bool lowerResolution )
    {
        if ( !_imageDecodeSlot.TryRun( stop, FrozenDecodeWait, ( ) => RasterDecoder.Decode( png, stop ), out var pixels ) )
        {
            return new OperationFailure( WorkerNoticeId.DesktopFreezeBusy );
        }

        if ( pixels is null )
        {
            return new OperationFailure( WorkerNoticeId.DesktopDecodeFailed );
        }

        var asset = new AssetId( Convert.ToHexStringLower( SHA256.HashData( png ) ) );

        return new FrozenCaptured( scene, new( asset, verified ), png, pixels ) { LowerResolution = lowerResolution };
    }
}
