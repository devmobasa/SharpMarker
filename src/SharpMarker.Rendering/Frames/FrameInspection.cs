using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;
using SkiaSharp;

namespace SharpMarker.Rendering;

/// <summary>Independent sharp render and process cache counters for diagnostic callers, without exposing Skia handles.</summary>
public static class FrameInspection
{
    public static long ResourceBytes => SKGraphics.GetResourceCacheTotalBytesUsed( );

    public static long FontBytes => SKGraphics.GetFontCacheUsed( );

    /// <param name="colors">The colour profile shown, so a snapshot matches the canvas; as drawn when null.</param>
    public static byte[] Snapshot( ImmutableArray<DisplayNode> nodes, Viewport viewport, float scale, Func<AssetId, ReadOnlyMemory<byte>?> assets,
        InkColors? colors = null )
    {
        using var text = new SkiaTextLayoutEngine( );
        using var composer = new FrameComposer( text, new ImageSource( assets ), colors: ( ) => colors ?? InkColors.AsDrawn );
        using var pixels = new SKBitmap( ( int ) MathF.Round( viewport.Size.Width * scale, MidpointRounding.AwayFromZero ),
            ( int ) MathF.Round( viewport.Size.Height * scale, MidpointRounding.AwayFromZero ), SKColorType.Bgra8888, SKAlphaType.Premul );

        var captured = nodes.RemoveAll( static node => node.Payload is QuestionMarksVisual );
        composer.Render( pixels, captured, viewport, scale, forceFull: true );
        using var image = SKImage.FromBitmap( pixels );
        using var data = image.Encode( SKEncodedImageFormat.Png, 100 );

        return data.ToArray( );
    }
}
