using System.Collections.Immutable;
using SharpMarker.Domain;

namespace SharpMarker.DesktopPreview;

internal static class PreviewInk
{
    internal static readonly Rgba Red = new( 255, 60, 60 );

    internal static readonly Rgba Blue = new( 40, 120, 255 );

    internal static readonly Rgba Yellow = new( 255, 210, 40 );

    internal static readonly Rgba White = new( 255, 255, 255 );

    internal static ImmutableArray<Rgba> Palette { get; } = [Red, Blue, Yellow, White, new( 20, 20, 20 ), new( 50, 200, 100 )];
}
