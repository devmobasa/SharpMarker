namespace SharpMarker.Platform.Wayland;

/// <summary>
/// Turns a captured buffer upright. A capture holds the upright output image as transformed by a <c>wl_output</c> transform T: its
/// rotations turn the image counter-clockwise, and its flipped forms mirror around the vertical axis before rotating. The upright image
/// undoes T exactly once, so each upright pixel is read from where T put it. wlr-screencopy may also store rows bottom first, its
/// <c>y_invert</c> flag, which applies to the buffer as stored.
/// </summary>
internal static class CaptureOrientation
{
    /// <summary>Quarter turns exchange the buffer's axes.</summary>
    internal static bool SwapsAxes( OutputTransform transform ) =>
        transform is OutputTransform.Rotated90 or OutputTransform.Rotated270 or OutputTransform.Flipped90 or OutputTransform.Flipped270;

    /// <summary>The upright size of a buffer that holds an image transformed by <paramref name="transform"/>.</summary>
    internal static (int Width, int Height) Upright( int bufferWidth, int bufferHeight, OutputTransform transform ) =>
        SwapsAxes( transform ) ? (bufferHeight, bufferWidth) : (bufferWidth, bufferHeight);

    /// <summary>Where the buffer holds upright pixel (<paramref name="x"/>, <paramref name="y"/>) of a width-by-height upright image.</summary>
    internal static (int X, int Y) ToBuffer( int x, int y, int width, int height, OutputTransform transform, bool yInvert )
    {
        var (column, row) = transform switch
        {
            OutputTransform.Rotated90 => (y, width - 1 - x),
            OutputTransform.Rotated180 => (width - 1 - x, height - 1 - y),
            OutputTransform.Rotated270 => (height - 1 - y, x),
            OutputTransform.Flipped => (width - 1 - x, y),
            OutputTransform.Flipped90 => (y, x),
            OutputTransform.Flipped180 => (x, height - 1 - y),
            OutputTransform.Flipped270 => (height - 1 - y, width - 1 - x),
            _ => (x, y)
        };

        var bufferHeight = SwapsAxes( transform ) ? width : height;

        return yInvert ? (column, bufferHeight - 1 - row) : (column, row);
    }
}
