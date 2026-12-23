using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Foundation;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.Rendering;

namespace SharpMarker.App;

/// <summary>
/// Owns the decodes that turn stored images into renderer pixels: the scene's background image and the images of objects. Both
/// admit through the operation policy, read the asset from a retained session snapshot on a worker within one budget, and wait a
/// bounded time for the shared codec before they defer. Each keeps its own completion and retry policy: a background decode
/// replaces the running one, retries a deferred decode after a second and shows a failed one as missing; object decodes run one
/// at a time, retry a deferred decode after a second and a failed one after five seconds.
/// </summary>
internal sealed partial class ImageDecodeCoordinator
{
    /// <summary>A decode worker stops after this budget.</summary>
    private static readonly TimeSpan WorkerBudget = TimeSpan.FromSeconds( 10 );

    /// <summary>A decode waits this long for the shared codec, then defers instead of failing.</summary>
    private static readonly TimeSpan CodecWait = TimeSpan.FromSeconds( 2 );

    private readonly InteractionController _controller;

    private readonly Func<Session, DecodeSource> _capture;

    private readonly OperationWorkers _workers;

    private readonly ImageDecodeSlot _codec;

    private readonly Action<Effect> _dispatch;

    private readonly Func<bool> _shown;

    private readonly Action<AssetId?> _refresh;

    private readonly TimeProvider _time;

    private readonly Action<AssetId>? _installed;

    /// <summary>Where the background's decode stands; <see cref="Change"/> is its one writer.</summary>
    private BackgroundDecode _background = BackgroundDecode.None.Now;

    private (AssetId Asset, RasterPixels Pixels)? _decodedBackground;

    private ImmutableArray<Shape> _objectSource;

    /// <summary>The pages other monitors keep, and the document they are read from, when the images followed were last gathered.</summary>
    private ImmutableDictionary<string, SceneId>? _viewPagesSource;

    private Document? _documentSource;

    private HashSet<AssetId> _objectAssets = [];

    /// <summary>The images shown, gathered again whenever what is shown changes, and swapped with those followed when they differ.</summary>
    private HashSet<AssetId> _gatheredAssets = [];

    private readonly HashSet<AssetId> _queuedObjects = [];

    private readonly HashSet<AssetId> _missingObjects = [];

    private readonly Dictionary<AssetId, RasterPixels> _objectPixels = [];

    private (AssetId Asset, OperationId Operation)? _objectFlight;

    private long? _objectRetryAt;

    /// <param name="capture">Takes the images a decode of the session reads. Called once for each decode, on the owner thread.</param>
    /// <param name="dispatch">Runs an effect on the owner thread, as the application runs every effect.</param>
    /// <param name="shown">Whether the overlay is shown. Decodes are scheduled only while it is.</param>
    /// <param name="refresh">Asks the overlay to repaint with new pixels for one asset, or for every asset.</param>
    /// <param name="installed">Told when the pixels of a background were installed, after the refresh.</param>
    internal ImageDecodeCoordinator( InteractionController controller, Func<Session, DecodeSource> capture, OperationWorkers workers,
        ImageDecodeSlot codec, Action<Effect> dispatch, Func<bool> shown, Action<AssetId?> refresh, TimeProvider time, Action<AssetId>? installed = null )
    {
        _controller = controller;
        _capture = capture;
        _workers = workers;
        _codec = codec;
        _dispatch = dispatch;
        _shown = shown;
        _refresh = refresh;
        _time = time;
        _installed = installed;
    }

    /// <summary>The time of the earliest retry, so the owner loop wakes for it.</summary>
    internal long? RetryAt => BackgroundRetryAt is { } background && _objectRetryAt is { } objects
        ? Math.Min( background, objects )
        : BackgroundRetryAt ?? _objectRetryAt;

    /// <summary>When a deferred background decode retries.</summary>
    private long? BackgroundRetryAt => _background is BackgroundDecode.Deferred deferred ? deferred.RetryAt : null;

    /// <summary>The renderer's decoded pixels for an asset. A miss queues an object decode or marks the background pending.</summary>
    internal RasterPixels? ReadPixels( AssetId asset )
    {
        if ( TryReadTile( asset, out var tile ) )
        {
            return tile;
        }

        if ( _objectAssets.Contains( asset ) && asset != BackgroundAsset( ) )
        {
            return ReadObjectPixels( asset );
        }

        if ( _decodedBackground is { } decoded && decoded.Asset == asset )
        {
            return decoded.Pixels;
        }

        // Painting precedes worker scheduling. New assets and retired caches are pending, not missing.
        Change( new( BackgroundStep.Painted, asset ) );

        return null;
    }

    /// <summary>Whether the renderer should wait for an asset's pixels rather than show it as missing.</summary>
    internal bool IsPending( AssetId asset ) => !_frozenTiles.ContainsKey( asset ) && IsDecodePending( asset );

    private bool IsDecodePending( AssetId asset ) => _objectAssets.Contains( asset ) && asset != BackgroundAsset( )
        ? !_missingObjects.Contains( asset )
        : _background.Pending;

    /// <summary>The renderer copied the pixels into its own cache, so this owner releases them.</summary>
    internal void PixelsConsumed( AssetId asset )
    {
        _objectPixels.Remove( asset );
        if ( _decodedBackground?.Asset == asset )
        {
            _decodedBackground = null;
        }
    }

    /// <summary>
    /// Another monitor's composer needs an image whose pixels the first one already took and released; it is decoded again on a worker,
    /// with the next admitted decode, instead of on the owner thread.
    /// </summary>
    internal void DecodeAgain( AssetId asset )
    {
        if ( IsReleased( asset ) )
        {
            _queuedObjects.Add( asset );
        }
    }

    /// <summary>A shown image whose pixels were taken and released, with no decode on its way and none known to fail.</summary>
    private bool IsReleased( AssetId asset ) => _objectAssets.Contains( asset ) &&
                                                !_objectPixels.ContainsKey( asset ) &&
                                                !_missingObjects.Contains( asset ) &&
                                                _objectFlight?.Asset != asset;

    /// <summary>Follows the background image, or the frozen desktop behind a transparent scene, and admits its decode.</summary>
    internal void ScheduleBackground( )
    {
        if ( !_shown( ) )
        {
            return;
        }

        var backdrop = ShownBackdrop( );
        var asset = backdrop.Picture?.Asset ?? (backdrop.IsLive ? _controller.State.Viewport.Frozen?.Asset : null);

        // A retry is for one image: once another or none is wanted it is retired, or its passed deadline would wake the owner loop forever.
        if ( _background is BackgroundDecode.Deferred retry && asset != retry.Asset )
        {
            Change( new( BackgroundStep.RetryDropped, asset ) );
        }

        if ( asset == _background.Requested )
        {
            return;
        }

        if ( _background is BackgroundDecode.Deferred deferred && asset == deferred.Asset && _time.GetTimestamp( ) < deferred.RetryAt )
        {
            return;
        }

        Change( new( BackgroundStep.Requested, asset ) );
        _decodedBackground = null;
        if ( asset is { } id )
        {
            Admit( OperationSlot.BackgroundDecode, id );
        }
    }

    /// <summary>What the shown page shows behind it, worked out again only when the page or its document changes, as this runs every step.</summary>
    private Backdrop ShownBackdrop( )
    {
        var page = _controller.State.ShownScene;
        var document = _controller.State.Session.Document;
        if ( _shownBackdrop is { } kept && ReferenceEquals( kept.Page, page ) && ReferenceEquals( kept.Document, document ) )
        {
            return kept.Backdrop;
        }

        var backdrop = document.BackdropOf( page );
        _shownBackdrop = (page, document, backdrop);

        return backdrop;
    }

    private (Scene Page, Document Document, Backdrop Backdrop)? _shownBackdrop;

    internal void StartBackground( DecodeBackgroundImage request, FrozenDesktop? frozen ) =>
        Start( request, request.Snapshot, frozen, request.Asset,
            static ( asset, pixels, deferred ) => deferred ? new BackgroundDecodeDeferred( asset ) : new BackgroundDecoded( asset, pixels ) );

    internal void StartObject( DecodeObjectImage request ) =>
        Start( request, request.Snapshot, null, request.Asset, static ( asset, pixels, deferred ) => new ObjectPixelsReady( asset, pixels, deferred ) );

    /// <summary>A deferred background decode retries after a second. A failed one, or a refused payload, stops waiting.</summary>
    internal void BackgroundCompleted( OperationId operation, OperationCompletion completion )
    {
        if ( !_controller.State.Operations.TrySlot( operation, out var slot ) || slot != OperationSlot.BackgroundDecode )
        {
            return;
        }

        var decode = completion as OperationCompletion<BackgroundDecodeResult>;
        var deferred = decode is not null && decode.TryGetValue( out var decoded ) ? decoded as BackgroundDecodeDeferred : null;
        if ( deferred is not null && deferred.Asset == _background.Requested )
        {
            Change( new( BackgroundStep.Deferred, deferred.Asset, SecondsFromNow( 1 ) ) );
        }
        else if ( decode is null or { Failure: not null } )
        {
            Change( new( BackgroundStep.Failed ) );
            _refresh( null );
        }
    }

    /// <summary>A failed object decode, or a refused payload of another type, retries the asset later.</summary>
    internal void ObjectCompleted( OperationId operation, OperationCompletion result )
    {
        if ( _objectFlight is not { } flight || flight.Operation != operation )
        {
            return;
        }

        _objectFlight = null;
        if ( result is not OperationCompletion<ObjectPixelsReady> { Failure: null } && _objectAssets.Contains( flight.Asset ) )
        {
            _queuedObjects.Add( flight.Asset );
            _objectRetryAt = SecondsFromNow( 5 );
        }
    }

    internal void InstallBackground( InstallBackgroundPixels result )
    {
        if ( result.Asset == _background.Requested )
        {
            Ready( result.Asset, result.Pixels );
        }
    }

    /// <summary>
    /// A freeze's pixels, decoded by its worker while the overlay was hidden. Installed with the freeze, they draw in the first frame
    /// shown after it, and no background decode starts for them.
    /// </summary>
    internal void InstallFrozen( AssetId asset, RasterPixels pixels )
    {
        if ( !_shown( ) )
        {
            return;
        }

        Ready( asset, pixels );
    }

    private void Ready( AssetId asset, RasterPixels? pixels )
    {
        Change( new( pixels is null ? BackgroundStep.Unreadable : BackgroundStep.Installed, asset ) );
        _decodedBackground = pixels is { } decoded ? (asset, decoded) : null;
        _refresh( asset );
        if ( pixels is not null )
        {
            _installed?.Invoke( asset );
        }
    }

    internal void InstallObject( InstallObjectPixels result )
    {
        if ( !_objectAssets.Contains( result.Asset ) )
        {
            return;
        }

        if ( result.Deferred )
        {
            _queuedObjects.Add( result.Asset );
            _objectRetryAt = SecondsFromNow( 1 );

            return;
        }

        if ( result.Pixels is { } pixels )
        {
            _objectPixels[result.Asset] = pixels;
            _missingObjects.Remove( result.Asset );
        }
        else
        {
            _missingObjects.Add( result.Asset );
        }

        _refresh( result.Asset );
    }

    /// <summary>A newly installed image asset is no longer missing, and a background still waiting for it is requested again.</summary>
    internal void AssetInstalled( AssetId asset )
    {
        _missingObjects.Remove( asset );
        if ( asset == _background.Requested && _background is not BackgroundDecode.Ready )
        {
            Change( new( BackgroundStep.AssetArrived, asset ) );
        }
    }

    /// <summary>A hidden overlay retires its background pixels; the next show requests them again.</summary>
    internal void Hidden( )
    {
        Change( new( BackgroundStep.Hidden ) );
        _decodedBackground = null;
    }

    private AssetId? BackgroundAsset( ) => _controller.State.Backdrop.Picture is { } background ? background.Asset : _controller.State.Viewport.Frozen?.Asset;

    private RasterPixels? ReadObjectPixels( AssetId asset )
    {
        if ( _objectPixels.TryGetValue( asset, out var pixels ) )
        {
            return pixels;
        }

        if ( !_missingObjects.Contains( asset ) && _objectFlight?.Asset != asset )
        {
            _queuedObjects.Add( asset );
        }

        return null;
    }

    /// <summary>
    /// Asks the operation policy to admit a decode of the slot, then runs its effects: the cancellation of a replaced decode and the
    /// request that starts the worker. An admitted object decode is in flight before its worker starts.
    /// </summary>
    private void Admit( OperationSlot slot, AssetId asset )
    {
        var outcome = slot == OperationSlot.ObjectDecode ? _controller.DecodeObject( asset ) : _controller.DecodeBackground( asset );
        foreach ( var effect in outcome.Effects )
        {
            if ( effect is DecodeObjectImage request )
            {
                _objectFlight = (asset, request.Operation);
                _queuedObjects.Remove( asset );
            }

            _dispatch( effect );
        }
    }

    /// <summary>Reads the asset from a retained snapshot on a worker and decodes it in the shared codec slot within the decode budget.</summary>
    private void Start<T>( OperationRequest<T> request, Session snapshot, FrozenDesktop? frozen, AssetId asset, Func<AssetId, RasterPixels?, bool, T> result )
        where T : notnull
    {
        var source = _capture( snapshot );
        _workers.Start( request, stop =>
        {
            using var budget = Deadline.Start( WorkerBudget, _time, stop );
            var reader = SnapshotAssets.Reader( source.Retained, frozen, source.Pending, budget.Token );
            RasterPixels? pixels = null;
            var deferred = reader( asset ) is { } png &&
                           !_codec.TryRun( budget.Token, CodecWait, ( ) => RasterDecoder.Decode( png, budget.Token ), out pixels );

            return result( asset, pixels, deferred );
        }, source.Retained );
    }

    private long SecondsFromNow( int seconds ) => _time.GetTimestamp( ) + seconds * _time.TimestampFrequency;

    private void Change( BackgroundChange change ) => _background = _background.After( change );
}
