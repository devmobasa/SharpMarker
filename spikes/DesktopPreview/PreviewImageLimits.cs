namespace SharpMarker.DesktopPreview;

/// <summary>Bounds before native TIFF conversion. Shared image admission remains authoritative afterward.</summary>
internal static class PreviewImageLimits
{
    internal const int MaximumEncodedBytes = 32 * 1024 * 1024;

    internal const int MaximumAxis = 16_384;

    internal const long MaximumPixels = 16_000_000;

    internal static bool IsWithinDimensions( long width, long height ) => width > 0 && height > 0 &&
        width <= MaximumAxis && height <= MaximumAxis && width * height <= MaximumPixels;
}
