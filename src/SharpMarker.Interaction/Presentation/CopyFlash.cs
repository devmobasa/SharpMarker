using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;

namespace SharpMarker.Interaction.Presentation;

/// <summary>
/// The accent outline flashed around what was just copied: its four corners on the output, as the selection frame draws them, and how far it
/// has faded.
/// </summary>
public sealed record CopyFlashVisual( SelectionFrameVisual Outline, float Opacity );

/// <summary>How the copy flash is timed, placed and drawn.</summary>
public static class CopyFlashValues
{
    /// <summary>How long the outline takes to fade out.</summary>
    public const double DurationMs = 350;

    /// <summary>The width of the outline's bright line, in pixels.</summary>
    public const float LineWidth = 2;

    /// <summary>The width of the fainter glow around the line, three times as wide.</summary>
    public const float GlowWidth = 6;

    /// <summary>How far the painted outline reaches from the line it follows: half its glow and a pixel of smoothing.</summary>
    public const float Reach = GlowWidth / 2 + 1;

    /// <summary>The gap between what was copied and the outline, in pixels on the output, so it does not cover the ink's edge.</summary>
    internal const float Gap = 4;
}

/// <summary>
/// What a copy flash outlines, in document space on one page, so it follows zoom and pan: a frame in its own axes, turned by
/// <paramref name="Angle"/> as the selection frame is, or an upright <paramref name="Region"/> of the screen, which stays inside the output.
/// </summary>
internal sealed record CopyFlashTarget( SceneId Scene, Rect2 Bounds, float Angle, bool Region )
{
    /// <summary>The frame the selection frame draws around <paramref name="shapes"/>; none without shapes.</summary>
    internal static CopyFlashTarget? Around( SceneId scene, IReadOnlyList<Shape> shapes, DocumentReadContext app ) =>
        SelectionFrame.For( shapes, app.Kinds, app.ShapeContext ) is { } frame ? new( scene, frame.Bounds, frame.Angle, false ) : null;

    /// <summary>A region a capture or a read took, given in document coordinates.</summary>
    internal static CopyFlashTarget Over( SceneId scene, Rect2 region ) => new( scene, region, 0, true );

    /// <summary>
    /// The outline as <paramref name="viewport"/> shows it on an output of <paramref name="size"/>, its gap away from the target; none where
    /// none of it is on the output.
    /// </summary>
    internal SelectionFrameVisual? Outline( Viewport viewport, Size2 size )
    {
        if ( Region )
        {
            return Inside( viewport.ToScreen( Bounds ).Inflate( CopyFlashValues.Gap ), size );
        }

        var frame = Bounds.Inflate( CopyFlashValues.Gap / viewport.Zoom );
        var turn = Affine2.Rotation( Angle, default );

        Point2 Shown( float x, float y ) => viewport.ToScreen( turn.Transform( new Point2( x, y ) ) );

        var topLeft = Shown( frame.Left, frame.Top );
        var topRight = Shown( frame.Right, frame.Top );
        var bottomRight = Shown( frame.Right, frame.Bottom );
        var bottomLeft = Shown( frame.Left, frame.Bottom );
        var outline = new SelectionFrameVisual( topLeft, topRight, bottomRight, bottomLeft, null );
        var output = new Rect2( 0, 0, size.Width, size.Height );

        return Extent( outline ).Intersect( output ) is null ? null : outline;
    }

    /// <summary>The area the painted outline covers, its reach around its corners.</summary>
    internal static Rect2 Extent( SelectionFrameVisual outline ) => Rect2
        .FromPoints( outline.TopLeft, outline.BottomRight )
        .Union( Rect2.FromPoints( outline.TopRight, outline.BottomLeft ) )
        .Inflate( CopyFlashValues.Reach );

    /// <summary>A screen region's outline kept inside the output by its reach, so the edge of a whole-output capture shows; none off it.</summary>
    private static SelectionFrameVisual? Inside( Rect2 shown, Size2 size )
    {
        var reach = CopyFlashValues.Reach;
        var room = new Rect2( reach, reach, MathF.Max( reach, size.Width - reach ), MathF.Max( reach, size.Height - reach ) );
        if ( shown.Intersect( room ) is not { IsEmpty: false } kept )
        {
            return null;
        }

        return new( new( kept.Left, kept.Top ), new( kept.Right, kept.Top ), new( kept.Right, kept.Bottom ), new( kept.Left, kept.Bottom ), null );
    }
}
