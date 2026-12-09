using SkiaSharp;

namespace SharpMarker.DesktopPreview.Tests;

/// <summary>Small images the preview tests paste, import and export.</summary>
internal static class TestImages
{
    /// <summary>An 8 × 6 PNG, red by default.</summary>
    internal static byte[] Png( SKColor? color = null )
    {
        using var bitmap = new SKBitmap( 8, 6 );
        bitmap.Erase( color ?? SKColors.Red );
        using var data = bitmap.Encode( SKEncodedImageFormat.Png, 100 );

        return data.ToArray( );
    }
}
