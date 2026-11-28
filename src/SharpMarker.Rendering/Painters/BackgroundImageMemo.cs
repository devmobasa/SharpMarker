using SharpMarker.Domain;
using SkiaSharp;

namespace SharpMarker.Rendering.Painters;

/// <summary>
/// The picture or frozen desktop beneath the drawing as the shape painter holds it: <see cref="None"/>; <see cref="Pending"/>, an asset whose
/// pixels had not come when it was asked for or retained, which only invalidating images or asking for another asset leaves; or
/// <see cref="Decoded"/>, the asset's image, which the painter owns and disposes as it moves to any other state.
/// </summary>
internal abstract record BackgroundImageMemo
{
    private BackgroundImageMemo( )
    {
    }

    internal static BackgroundImageMemo Nothing { get; } = new None( );

    internal sealed record None : BackgroundImageMemo;

    internal sealed record Pending( AssetId Id ) : BackgroundImageMemo;

    internal sealed record Decoded( AssetId Id, SKImage Image ) : BackgroundImageMemo;

    /// <summary>The memo of an asset just decoded: its image, or waiting for its pixels when there was none.</summary>
    internal static BackgroundImageMemo Of( AssetId asset, SKImage? image ) => image is null ? new Pending( asset ) : new Decoded( asset, image );

    /// <summary>The image held for this asset; none while it waits for its pixels, or while another asset or nothing is held.</summary>
    internal SKImage? ImageOf( AssetId asset ) => this is Decoded decoded && decoded.Id == asset ? decoded.Image : null;

    /// <summary>Whether this asset is held, decoded or waiting for its pixels, so that asking for it again decodes nothing.</summary>
    internal bool Holds( AssetId asset ) => Held == asset;

    /// <summary>
    /// Whether invalidating the images of <paramref name="asset"/>, or of all of them when none, lets go of what is held: an asset waiting
    /// for its pixels is tried again whichever images changed, and a decoded one is dropped only when its own did.
    /// </summary>
    internal bool IsDroppedBy( AssetId? asset ) => this is Pending || this is Decoded decoded && decoded.Id == asset;

    private AssetId? Held => this switch
    {
        Pending pending => pending.Id,
        Decoded decoded => decoded.Id,
        _ => null
    };
}
