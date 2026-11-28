using SharpMarker.Domain;

namespace SharpMarker.Services.Previews;

public static partial class StylePreviewScene
{
    /// <summary>The approved sample's logical positions, independent of the output bitmap's size.</summary>
    private static class DrawingSample
    {
        internal static readonly Point2 PenOrigin = new( 24, 146 );

        internal static readonly Point2 HighlighterOrigin = new( 28, 62 );

        internal static readonly Point2 HighlighterEnd = new( 120, 0 );

        internal static readonly Point2 HighlighterTextOrigin = new( 34, 49 );

        internal static readonly Point2 ArrowOrigin = new( 262, 142 );

        internal static readonly Point2 ArrowEnd = new( 100, -46 );

        internal static readonly Point2 LabelOrigin = new( 262, 42 );
    }

    private static class PresetSample
    {
        internal const float CalloutRadius = 42;

        internal static readonly Point2 PenOrigin = new( 95, 112 );

        internal static readonly Point2 HighlighterOrigin = new( 60, 88 );

        internal static readonly Point2 HighlighterEnd = new( 280, 0 );

        internal static readonly Point2 LineOrigin = new( 70, 112 );

        internal static readonly Point2 LineEnd = new( 260, -48 );

        internal static readonly Point2 BoxOrigin = new( 110, 38 );

        internal static readonly Size2 BoxSize = new( 180, 100 );

        internal static readonly Point2 CalloutOrigin = new( 200, 88 );

        internal static readonly Point2 PolygonOrigin = new( 100, 28 );

        internal static readonly Point2 TextOrigin = new( 158, 48 );
    }
}
