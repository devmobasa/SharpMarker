using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Foundation;
using SharpMarker.Services.Capture;

namespace SharpMarker.App;

/// <summary>
/// The desktop frozen for this showing, held in memory only. A raw capture arrives without its PNG, so the overlay can return with
/// the pixels as soon as the capture does. The PNG is encoded once, by <see cref="FrozenPngs"/> or by the first reader that needs it sooner;
/// a desktop that retires before its turn is encoded only if a reader still asks. The renderer draws the pixels themselves, so only a
/// diagnostics snapshot reads the PNG on the owner thread.
/// </summary>
internal sealed class FrozenDesktop
{
    private readonly object _gate = new( );

    private readonly Func<RasterPixels, byte[]?> _encode;

    private RasterPixels? _raw;

    private Task<ReadOnlyMemory<byte>?>? _png;

    private volatile bool _retired;

    /// <param name="encode">Encodes a raw capture; tests replace <see cref="CapturePixels.Png"/> to control its timing.</param>
    internal FrozenDesktop( AssetId id, ReadOnlyMemory<byte> png, RasterPixels? pixels, FrozenPngs encoder, Func<RasterPixels, byte[]?>? encode = null )
    {
        Id = id;
        _encode = encode ?? CapturePixels.Png;
        if ( !png.IsEmpty || pixels is null )
        {
            _png = Task.FromResult<ReadOnlyMemory<byte>?>( png.IsEmpty ? null : png );

            return;
        }

        _raw = pixels;
        encoder.Queue( this );
    }

    internal AssetId Id { get; }

    /// <summary>Test observation after a reader queues its cancellable wait for an existing encode; must not block.</summary>
    internal Action? ReaderWaiting { get; init; }

    /// <summary>
    /// Every monitor's frozen pixels in a freeze of every monitor, by their assets, so a worker that renders a blur across a seam, as an export
    /// does, samples the neighbouring monitor's pixels as the overlay does.
    /// </summary>
    internal ImmutableDictionary<AssetId, RasterPixels> Tiles { get; init; } = ImmutableDictionary<AssetId, RasterPixels>.Empty;

    /// <summary>
    /// The PNG, or null when it could not be encoded. A reader waits for an encode running elsewhere only while its token allows, and
    /// encodes on its own worker when none has started.
    /// </summary>
    internal ReadOnlyMemory<byte>? Png( CancellationToken stop )
    {
        stop.ThrowIfCancellationRequested( );
        var encoding = Encoding( );

        // A reader may have encoded on this worker. Native encoding cannot stop midway, so recheck before returning its result.
        stop.ThrowIfCancellationRequested( );

        var reading = encoding.WaitAsync( stop );
        if ( !reading.IsCompleted )
        {
            ReaderWaiting?.Invoke( );
        }

        return reading
            .GetAwaiter( )
            .GetResult( );
    }

    /// <summary>
    /// The raster, for a crop: the raw capture while it is still held, else its PNG decoded. Null when neither can be had while the token
    /// allows.
    /// </summary>
    internal RasterPixels? Pixels( CancellationToken stop )
    {
        lock ( _gate )
        {
            if ( _raw is { } raw )
            {
                return raw;
            }
        }

        return Png( stop ) is { } png ? CapturePixels.Decode( png.ToArray( ) ) : null;
    }

    /// <summary>The desktop is no longer shown, so its queued encode is skipped. A reader that still holds it encodes it.</summary>
    internal void Retire( ) => _retired = true;

    /// <summary>The queued encode, when its turn comes.</summary>
    internal void EncodeUnlessRetired( )
    {
        if ( !_retired )
        {
            _ = Encoding( );
        }
    }

    /// <summary>Starts the encode on this thread, or returns the one already started. The raster is released once encoded.</summary>
    private Task<ReadOnlyMemory<byte>?> Encoding( )
    {
        TaskCompletionSource<ReadOnlyMemory<byte>?> encoding;
        RasterPixels raw;
        lock ( _gate )
        {
            if ( _png is { } started )
            {
                return started;
            }

            encoding = new( TaskCreationOptions.RunContinuationsAsynchronously );
            _png = encoding.Task;
            raw = _raw!.Value;
        }

        try
        {
            encoding.SetResult( _encode( raw ) is { } bytes ? new ReadOnlyMemory<byte>( bytes ) : null );
        }
        catch ( Exception error ) when ( !FailureCause.IsOutOfMemory( error ) )
        {
            encoding.SetException( error );
        }
        finally
        {
            lock ( _gate )
            {
                _raw = null;
            }
        }

        return encoding.Task;
    }
}
