using SharpMarker.Domain;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Canvas;

/// <summary>The size of a shape as it is dragged, in a small label by the pointer, painted like the measure tool's size label.</summary>
public sealed record SizeBadgeVisual( string Text );

/// <summary>
/// The size badge of a shape drag: its text in scene units, which do not change with zoom, and its place beside the pointer. It is chrome
/// in the presentation layer, so a capture, an export and a replay never hold it, and it is hidden where the recognition chip is.
/// </summary>
internal static class ShapeSizeBadge
{
    /// <summary>The badge's size in screen pixels, as the measure tool's size label.</summary>
    internal const float Width = 112;

    internal const float Height = 24;

    /// <summary>The space between the pointer and the badge, so that the badge is never under it.</summary>
    internal const float PointerGap = 15;

    /// <summary>The least space between the badge and an edge of the viewport.</summary>
    internal const float ViewportMargin = 6;

    private const string Owner = "shape-size-badge";

    internal static bool IsEnabled( ISizeBadgeContext app ) => app is { ShowShapeSize: true, HidePresentation: false };

    internal static string BoxText( Rect2 box, PaintText text ) =>
        text.BoxSize( MathF.Round( box.Width ), MathF.Round( box.Height ) );

    internal static string LengthText( Vector2 delta, PaintText text ) => text.Length( MathF.Round( delta.Length ) );

    internal static void Add( DisplayListBuilder builder, string text, Point2 pointer, Size2 viewport )
    {
        var left = Place( pointer.X, Width, viewport.Width );
        var top = Place( pointer.Y, Height, viewport.Height );
        var bounds = new Rect2( left, top, left + Width, top + Height );

        builder.Add( new( new( NodeLayer.Presentation, Owner, 0 ), bounds, NodeSpace.Screen, new SizeBadgeVisual( text ) ) );
    }

    /// <summary>The start of the badge on one axis: after the pointer, before it where that would leave the viewport, kept inside by the margin.</summary>
    internal static float Place( float pointer, float extent, float viewport )
    {
        var start = pointer + PointerGap;
        if ( start + extent + ViewportMargin > viewport )
        {
            start = pointer - PointerGap - extent;
        }

        var last = MathF.Max( ViewportMargin, viewport - extent - ViewportMargin );

        return Math.Clamp( start, ViewportMargin, last );
    }
}
