using SharpMarker.Domain;

namespace SharpMarker.DesktopPreview;

internal readonly record struct PreviewFrameMetrics( int Width, int Height, float Scale, Rect2? Damage, long Copied, TimeSpan Compose, TimeSpan Copy,
    long PointerSamples, long PointerEvents )
{
    internal string Describe( ) => $"{Width}×{Height} @{Scale:0.##} | damage {Damage} | copied {Copied} B | " +
                                  $"compose {Compose.TotalMilliseconds:0.##} ms / copy {Copy.TotalMilliseconds:0.##} ms | " +
                                  $"pointer {PointerSamples} samples / {PointerEvents} events";
}
