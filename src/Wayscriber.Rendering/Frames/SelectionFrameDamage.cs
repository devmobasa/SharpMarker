using Wayscriber.Domain;
using Wayscriber.Interaction.Runtime.Core;
using Wayscriber.Rendering.Painters;

namespace Wayscriber.Rendering;

/// <summary>
/// Axis-aligned selection frames paint the same pixels under any clip, so each change damages the strips along their edges,
/// rotate-handle line and object outlines rather than the whole area inside the frame. Rotated frames and outlines fall back
/// to whole-node damage so Skia does not smooth clipped slanted lines differently.
/// </summary>
internal static class SelectionFrameDamage
{
    internal static bool IsAxisAligned( DisplayNode node )
    {
        if ( !IsPlainSelectionFrame( node ) || node.Payload is not SelectionFrameVisual selection )
        {
            return false;
        }

        if ( !IsBoxAxisAligned( selection.TopLeft, selection.TopRight, selection.BottomRight, selection.BottomLeft ) )
        {
            return false;
        }

        foreach ( var outline in selection.Objects )
        {
            if ( !IsBoxAxisAligned( outline.TopLeft, outline.TopRight, outline.BottomRight, outline.BottomLeft ) )
            {
                return false;
            }
        }

        return true;
    }

    internal static bool Apply( DisplayNode? old, DisplayNode? node, float scale, DamageRegions damage )
    {
        if ( !IsSelectionFrameChange( old, node ) )
        {
            return false;
        }

        Edges( old, scale, damage );
        Edges( node, scale, damage );

        return true;
    }

    private static bool IsSelectionFrameChange( DisplayNode? old, DisplayNode? node ) =>
        (old is not null || node is not null) && IsAxisAlignedOrNone( old ) && IsAxisAlignedOrNone( node );

    private static bool IsAxisAlignedOrNone( DisplayNode? node ) => node is null || IsAxisAligned( node );

    private static bool IsPlainSelectionFrame( DisplayNode node ) =>
        node is { Payload: SelectionFrameVisual, Space: NodeSpace.Screen, Offset: { X: 0, Y: 0 }, CoordinateScale: 1 };

    private static bool IsBoxAxisAligned( Point2 topLeft, Point2 topRight, Point2 bottomRight, Point2 bottomLeft ) =>
        topLeft.Y == topRight.Y &&
        topRight.X == bottomRight.X &&
        bottomRight.Y == bottomLeft.Y &&
        bottomLeft.X == topLeft.X;

    private static void Edges( DisplayNode? node, float scale, DamageRegions damage )
    {
        if ( node?.Payload is not SelectionFrameVisual selection )
        {
            return;
        }

        BoxEdges( selection.TopLeft, selection.TopRight, selection.BottomRight, selection.BottomLeft, scale, damage );
        foreach ( var outline in selection.Objects )
        {
            BoxEdges( outline.TopLeft, outline.TopRight, outline.BottomRight, outline.BottomLeft, scale, damage );
        }

        if ( selection.RotateHandle is { } handle )
        {
            var top = new Point2( (selection.TopLeft.X + selection.TopRight.X) / 2, (selection.TopLeft.Y + selection.TopRight.Y) / 2 );
            damage.Add( Painted( Rect2.FromPoints( top, handle ), scale ) );
        }
    }

    private static void BoxEdges( Point2 topLeft, Point2 topRight, Point2 bottomRight, Point2 bottomLeft, float scale, DamageRegions damage )
    {
        damage.Add( Painted( Rect2.FromPoints( topLeft, topRight ), scale ) );
        damage.Add( Painted( Rect2.FromPoints( topRight, bottomRight ), scale ) );
        damage.Add( Painted( Rect2.FromPoints( bottomRight, bottomLeft ), scale ) );
        damage.Add( Painted( Rect2.FromPoints( bottomLeft, topLeft ), scale ) );
    }

    private static Rect2 Painted( Rect2 box, float scale ) => ShapePainter.DeviceRect( box.Inflate( 2 ), scale );
}
