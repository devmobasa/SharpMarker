using SkiaSharp;

namespace SharpMarker.DesktopPreview.Tests;

/// <summary>Small images the preview tests paste, import and export.</summary>
internal static class TestImages
{
    /// <summary>An 8 × 6 red PNG.</summary>
    internal static byte[] Png( )
    {
        using var bitmap = new SKBitmap( 8, 6 );
        bitmap.Erase( SKColors.Red );
        using var data = bitmap.Encode( SKEncodedImageFormat.Png, 100 );

        return data.ToArray( );
    }
}
