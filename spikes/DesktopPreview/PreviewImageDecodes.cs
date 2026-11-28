using System.Collections.Immutable;
using Avalonia.Threading;
using SharpMarker.Domain;
using SharpMarker.Interaction;
using SharpMarker.Rendering;

namespace SharpMarker.DesktopPreview;

/// <summary>The owner schedules typed decodes; workers return managed pixels and never share live Skia objects.</summary>
internal sealed class PreviewImageDecodes( PreviewSession session, PreviewImageCodec codec, TimeProvider time ) : IDisposable
{
    private readonly Dictionary<AssetId, RasterPixels> _pixels = [];

    private readonly Dictionary<AssetId, long> _retry = [];

    private readonly HashSet<AssetId> _missing = [];

    private readonly Dictionary<OperationId, (AssetId Asset, bool Background)> _flights = [];

    private readonly HashSet<AssetId> _wanted = [];

    private AssetId? _background;

    private ITimer? _timer;

    private long _epoch;

    private bool _disposed;

    private Document? _document;

    private ImmutableArray<Shape> _shapes;

    internal bool Active
    {
        get;
        set
        {
            field = value;
            if ( !value )
            {
                StopTimer( );
            }
        }
    }

    internal void BeginFrame( )
    {
        var state = session.Controller.State;
        var document = state.Session.Document;
        var shapes = state.ShownScene.Shapes;
        if ( ReferenceEquals( document, _document ) && shapes == _shapes )
        {
            return;
        }

        _document = document;
        _shapes = shapes;
        _wanted.Clear( );
        foreach ( var shape in shapes )
        {
            _wanted.UnionWith( state.Kinds.For( shape ).Inspect( shape, document.Assets ).Assets );
        }

        if ( state.Backdrop.Picture is { } background )
        {
            _wanted.Add( background.Asset );
        }

        foreach ( var asset in _pixels.Keys.Except( _wanted ).ToArray( ) )
        {
            _pixels.Remove( asset );
        }

        _missing.IntersectWith( _wanted );
    }

    internal RasterPixels? Read( AssetId asset )
    {
        _wanted.Add( asset );

        return _pixels.GetValueOrDefault( asset );
    }

    internal bool IsPending( AssetId asset ) => !_missing.Contains( asset );

    internal void Consumed( AssetId asset ) => _pixels.Remove( asset );

    internal void Invalidate( AssetId asset )
    {
        _pixels.Remove( asset );
        _retry.Remove( asset );
        _missing.Remove( asset );
        session.InvalidateImage( asset );
    }

    internal void Schedule( )
    {
        StopTimer( );
        if ( _disposed || !Active || !session.CanRestoreOperations )
        {
            return;
        }

        _background = session.Controller.State.Backdrop.Picture?.Asset;
        RetireFlights( );
        foreach ( var asset in _retry.Keys.Except( _wanted ).ToArray( ) )
        {
            _retry.Remove( asset );
        }

        foreach ( var asset in _wanted.ToArray( ) )
        {
            if ( !CanStart( asset ) )
            {
                continue;
            }

            var outcome = asset == _background ? session.Controller.DecodeBackground( asset ) : session.Controller.DecodeObject( asset );
            session.Apply( outcome );
        }

        ScheduleRetry( );
    }

    private void ScheduleRetry( )
    {
        var now = time.GetTimestamp( );
        var future = _retry.Values.Where( due => due > now ).ToArray( );
        if ( future.Length > 0 )
        {
            // A due object waits for the in-flight slot's completion; it must not poll a busy slot every millisecond.
            var delay = time.GetElapsedTime( now, future.Min( ) );
            var epoch = _epoch;
            _timer = time.CreateTimer( _ => Dispatcher.UIThread.Post( ( ) => Retry( epoch ) ), null, delay, Timeout.InfiniteTimeSpan );
        }
    }

    private void RetireFlights( )
    {
        foreach ( var pair in _flights.ToArray( ) )
        {
            if ( !session.Controller.State.Operations.TrySlot( pair.Key, out _ ) )
            {
                _flights.Remove( pair.Key );
                Defer( pair.Value.Asset, DecodeLimits.FailedRetrySeconds );
            }
        }
    }

    private bool CanStart( AssetId asset ) => session.Snapshot.Document.Assets.ContainsKey( asset ) &&
        !_pixels.ContainsKey( asset ) && !session.HoldsImage( asset ) && !_missing.Contains( asset ) &&
        !_flights.Values.Any( flight => flight.Asset == asset ) &&
        (!_retry.TryGetValue( asset, out var due ) || due <= time.GetTimestamp( )) &&
        (asset == _background || !session.Controller.State.Operations.IsBusy( OperationSlot.ObjectDecode ));

    internal void Start( OperationRequest request, AssetId asset, Session snapshot )
    {
        if ( !session.Controller.State.Operations.TrySlot( request.Operation, out _ ) )
        {
            return;
        }

        _flights[request.Operation] = (asset, request is DecodeBackgroundImage);
        _retry.Remove( asset );

        var retained = session.CaptureAssets( snapshot );
        _ = session.RunOperation( request, stop => Task.Run( ( ) => DecodePixels( request, asset, retained, stop ) ) );
    }

    private OperationCompletion DecodePixels( OperationRequest request, AssetId asset, PreviewAssetSnapshot retained, CancellationToken stop )
    {
        using ( retained )
        {
            using var budget = CancellationTokenSource.CreateLinkedTokenSource( stop );
            budget.CancelAfter( TimeSpan.FromSeconds( DecodeLimits.WorkerBudgetSeconds ) );
            var bytes = retained.Read( asset, budget.Token );
            RasterPixels? pixels = null;
            var deferred = bytes is { } encoded && !codec.TryRun( budget.Token, TimeSpan.FromSeconds( DecodeLimits.CodecWaitSeconds ),
                ( ) => RasterDecoder.Decode( encoded, budget.Token ), out pixels );
            if ( request is DecodeBackgroundImage )
            {
                BackgroundDecodeResult result = new BackgroundDecoded( asset, pixels );
                if ( deferred )
                {
                    result = new BackgroundDecodeDeferred( asset );
                }

                return OperationCompletion.Of( result );
            }

            return OperationCompletion.Of( new ObjectPixelsReady( asset, pixels, deferred ) );
        }
    }

    internal void Completed( Completed completion )
    {
        if ( !_flights.Remove( completion.Operation, out var flight ) )
        {
            return;
        }

        if ( completion.Result is OperationCompletion<BackgroundDecodeResult> background &&
             background.TryGetValue( out var result ) && result is BackgroundDecodeDeferred )
        {
            Defer( flight.Asset, DecodeLimits.DeferredRetrySeconds );
        }
        else if ( completion.Result.Failure is not null )
        {
            if ( flight.Background )
            {
                _missing.Add( flight.Asset );
                session.InvalidateImage( flight.Asset );
            }
            else
            {
                Defer( flight.Asset, DecodeLimits.FailedRetrySeconds );
            }
        }
    }

    internal void Install( AssetId asset, RasterPixels? pixels, bool deferred )
    {
        if ( deferred )
        {
            Defer( asset, DecodeLimits.DeferredRetrySeconds );

            return;
        }

        if ( pixels is { } decoded )
        {
            _pixels[asset] = decoded;
            _missing.Remove( asset );
        }
        else
        {
            _missing.Add( asset );
        }

        session.InvalidateImage( asset );
    }

    private void Defer( AssetId asset, int seconds )
    {
        _retry[asset] = time.GetTimestamp( ) + seconds * time.TimestampFrequency;
    }

    private void Retry( long epoch )
    {
        if ( !_disposed && epoch == _epoch && Active )
        {
            Schedule( );
            session.NotifyOperationChanged( );
        }
    }

    internal void Reset( )
    {
        StopTimer( );
        _pixels.Clear( );
        _wanted.Clear( );
        _retry.Clear( );
        _missing.Clear( );
        _flights.Clear( );
        _document = null;
        _shapes = default;
    }

    private void StopTimer( )
    {
        _epoch++;
        _timer?.Dispose( );
        _timer = null;
    }

    public void Dispose( )
    {
        _disposed = true;
        Reset( );
    }

    private static class DecodeLimits
    {
        internal const int CodecWaitSeconds = 2;

        internal const int WorkerBudgetSeconds = 10;

        internal const int DeferredRetrySeconds = 1;

        internal const int FailedRetrySeconds = 5;

    }
}
