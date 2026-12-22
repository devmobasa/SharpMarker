using SharpMarker.Domain;
using SkiaSharp;

namespace SharpMarker.Rendering;

/// <summary>
/// Where a renderer's images come from: encoded bytes it decodes itself, or pixels decoded elsewhere that it takes over, or images another
/// painter owns, which it only borrows; and whether an image's pixels are still on their way. The composer and its shape painter read one.
/// </summary>
public interface IImageSource
{
    /// <summary>Whether images arrive decoded elsewhere, through <see cref="Decoded"/>, instead of as bytes to decode.</summary>
    bool Predecoded { get; }

    /// <summary>Whether images are borrowed from another painter, used as they are: then nothing is decoded, cached or disposed here.</summary>
    bool Lends { get; }

    /// <summary>An image's encoded bytes, or none.</summary>
    ReadOnlyMemory<byte>? Encoded( AssetId asset );

    /// <summary>
    /// An image's pixels decoded elsewhere, or none until they are. When images are not <see cref="Predecoded"/>, those that it has none for
    /// are decoded from their bytes.
    /// </summary>
    RasterPixels? Decoded( AssetId asset );

    /// <summary>Tells the source that the pixels it gave for an image are now held as an image, so it may let them go.</summary>
    void Consumed( AssetId asset );

    /// <summary>Whether an image's pixels are still on their way, so that nothing is drawn for it yet.</summary>
    bool IsPending( AssetId asset );

    /// <summary>An image another painter owns, when <see cref="Lends"/>.</summary>
    SKImage? Borrowed( AssetId asset );

    /// <summary>How much smaller than the picture a borrowed image is, along each side; a crop is in the picture's own pixels.</summary>
    Vector2 CopyScale( AssetId asset ) => new( 1, 1 );
}

/// <summary>An image source made of the callbacks a host already has; any of them may be absent.</summary>
/// <param name="lent">The pixels of the images a caller already has decoded; the others are decoded from their bytes.</param>
public sealed class ImageSource( Func<AssetId, ReadOnlyMemory<byte>?>? assets = null, Func<AssetId, RasterPixels?>? decodedAssets = null,
    Func<AssetId, bool>? pending = null, Action<AssetId>? consumed = null, Func<AssetId, SKImage?>? borrowed = null,
    Func<AssetId, Vector2>? copyScale = null, Func<AssetId, RasterPixels?>? lent = null ) : IImageSource
{
    public bool Predecoded => decodedAssets is not null;

    public bool Lends => borrowed is not null;

    public ReadOnlyMemory<byte>? Encoded( AssetId asset ) => assets?.Invoke( asset );

    public RasterPixels? Decoded( AssetId asset ) => (decodedAssets ?? lent)?.Invoke( asset );

    public void Consumed( AssetId asset ) => consumed?.Invoke( asset );

    public bool IsPending( AssetId asset ) => pending?.Invoke( asset ) == true;

    public SKImage? Borrowed( AssetId asset ) => borrowed?.Invoke( asset );

    public Vector2 CopyScale( AssetId asset ) => copyScale?.Invoke( asset ) ?? new( 1, 1 );
}
