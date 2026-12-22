using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Interaction.Capture;
using SharpMarker.Interaction.Pickers;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Rendering.Painters;

namespace SharpMarker.Rendering;

/// <summary>
/// The scrim of the region picker and the measure ruler covers the output, so repainting it whole for each pointer motion would recompose every
/// pixel. It paints exactly under any clip, so only what changed in it is damaged, and the loupe or other chrome changing over it does not
/// spread to the whole scrim.
/// </summary>
public sealed partial class FrameComposer
{
    /// <summary>
    /// Damages what changed between two frames of the same scrim: the area between the old and the new region, the bands around the region's
    /// edges that moved or whose ends moved, where its outline and corner marks are, and the window frames, the size chip and the legend where
    /// they changed. Answers false where the node itself changed otherwise, and its whole bounds are damaged as for other chrome.
    /// </summary>
    private static bool RegionMotionDamage( DisplayNode? old, DisplayNode node, float scale, DamageRegions damage )
    {
        if ( old?.Payload is not ScreenRegionVisual before || node.Payload is not ScreenRegionVisual after || before == after || !IsSameScrim( old, node ) )
        {
            return false;
        }

        var beforeHole = Hole( before.Region, node.Bounds );
        var afterHole = Hole( after.Region, node.Bounds );
        Between( beforeHole, afterHole, scale, damage );
        RegionEdges( beforeHole, afterHole, before.Window != after.Window, scale, damage );
        if ( before.Candidates != after.Candidates )
        {
            Frames( before.Candidates, scale, damage );
            Frames( after.Candidates, scale, damage );
        }

        if ( before.Size != after.Size || before.SizeBounds != after.SizeBounds )
        {
            damage.Add( Painted( before.SizeBounds, scale ) );
            damage.Add( Painted( after.SizeBounds, scale ) );
        }

        if ( before.Legend != after.Legend )
        {
            damage.Add( Painted( HintStrip.In( node.Bounds ), scale ) );
        }

        return true;
    }

    /// <summary>Whether two nodes show the scrim in the same place and the same way, so that only their payloads differ.</summary>
    private static bool IsSameScrim( DisplayNode old, DisplayNode node ) => old.Bounds == node.Bounds && old.Space == node.Space &&
        old.Offset == node.Offset && old.CoordinateScale == node.CoordinateScale && old.Opacity == node.Opacity && old.Language == node.Language;

    /// <summary>The region as the scrim cuts it out: inside the output, and none where nothing of it is.</summary>
    private static Rect2? Hole( Rect2? region, Rect2 bounds ) => region is { } box ? Intersection( box, bounds ) : null;

    private static Rect2? Intersection( Rect2 a, Rect2 b )
    {
        var left = MathF.Max( a.Left, b.Left );
        var top = MathF.Max( a.Top, b.Top );
        var right = MathF.Min( a.Right, b.Right );
        var bottom = MathF.Min( a.Bottom, b.Bottom );

        return right > left && bottom > top ? new Rect2( left, top, right, bottom ) : null;
    }

    /// <summary>The scrim where one hole is cut out and the other is not: the strips of their union outside their intersection.</summary>
    private static void Between( Rect2? before, Rect2? after, float scale, DamageRegions damage )
    {
        if ( before == after )
        {
            return;
        }

        if ( before is not { } a || after is not { } b || Intersection( a, b ) is not { } inner )
        {
            damage.Add( Painted( before, scale ) );
            damage.Add( Painted( after, scale ) );

            return;
        }

        var outer = a.Union( b );
        damage.Add( Painted( new Rect2( outer.Left, outer.Top, outer.Right, inner.Top ), scale ) );
        damage.Add( Painted( new Rect2( outer.Left, inner.Bottom, outer.Right, outer.Bottom ), scale ) );
        damage.Add( Painted( new Rect2( outer.Left, inner.Top, inner.Left, inner.Bottom ), scale ) );
        damage.Add( Painted( new Rect2( inner.Right, inner.Top, outer.Right, inner.Bottom ), scale ) );
    }

    /// <summary>
    /// The outline and corner marks around the holes: each edge's band where the edge moved, else the bands around its ends that moved. A new
    /// outline style, a hole appearing or going, or corner marks of another length change every edge.
    /// </summary>
    private static void RegionEdges( Rect2? before, Rect2? after, bool restyled, float scale, DamageRegions damage )
    {
        if ( before is not { } a || after is not { } b )
        {
            EveryEdge( before, scale, damage );
            EveryEdge( after, scale, damage );

            return;
        }

        var whole = restyled || RegionScrimPainter.CornerArm( RenderPrimitives.Rect( a ) ) != RegionScrimPainter.CornerArm( RenderPrimitives.Rect( b ) );
        EdgeChange( (a.Left, a.Top, a.Bottom), (b.Left, b.Top, b.Bottom), true, whole, scale, damage );
        EdgeChange( (a.Right, a.Top, a.Bottom), (b.Right, b.Top, b.Bottom), true, whole, scale, damage );
        EdgeChange( (a.Top, a.Left, a.Right), (b.Top, b.Left, b.Right), false, whole, scale, damage );
        EdgeChange( (a.Bottom, a.Left, a.Right), (b.Bottom, b.Left, b.Right), false, whole, scale, damage );
    }

    private static void EdgeChange( (float Across, float From, float To) before, (float Across, float From, float To) after, bool vertical, bool whole,
        float scale, DamageRegions damage )
    {
        if ( whole || before.Across != after.Across )
        {
            Band( before.From, before.To, before.Across, vertical, scale, damage );
            Band( after.From, after.To, after.Across, vertical, scale, damage );

            return;
        }

        if ( before.From != after.From )
        {
            Band( MathF.Min( before.From, after.From ), MathF.Max( before.From, after.From ), before.Across, vertical, scale, damage );
        }

        if ( before.To != after.To )
        {
            Band( MathF.Min( before.To, after.To ), MathF.Max( before.To, after.To ), before.Across, vertical, scale, damage );
        }
    }

    private static void EveryEdge( Rect2? hole, float scale, DamageRegions damage )
    {
        if ( hole is not { } box )
        {
            return;
        }

        Band( box.Top, box.Bottom, box.Left, true, scale, damage );
        Band( box.Top, box.Bottom, box.Right, true, scale, damage );
        Band( box.Left, box.Right, box.Top, false, scale, damage );
        Band( box.Left, box.Right, box.Bottom, false, scale, damage );
    }

    /// <summary>The frames around the windows keys can choose, which appear and go with window choice.</summary>
    private static void Frames( ImmutableArray<Rect2> windows, float scale, DamageRegions damage )
    {
        if ( windows.IsDefaultOrEmpty )
        {
            return;
        }

        foreach ( var window in windows )
        {
            EveryEdge( window, scale, damage );
        }
    }

    /// <summary>A band along an edge from <paramref name="from"/> to <paramref name="to"/>, as far as the outline and corner marks reach.</summary>
    private static void Band( float from, float to, float across, bool vertical, float scale, DamageRegions damage )
    {
        var reach = RegionScrimPainter.RegionEdgeReach;
        if ( vertical )
        {
            damage.Add( ShapePainter.DeviceRect( new( across - reach, from - reach, across + reach, to + reach ), scale ) );
        }
        else
        {
            damage.Add( ShapePainter.DeviceRect( new( from - reach, across - reach, to + reach, across + reach ), scale ) );
        }
    }

    /// <summary>A painted rectangle in device pixels, with room for its smoothed edges.</summary>
    private static Rect2? Painted( Rect2? box, float scale ) => box is { } shown ? ShapePainter.DeviceRect( shown.Inflate( 2 ), scale ) : null;
}
