using System.Collections.Immutable;

namespace SharpMarker.Domain.Kinds;

/// <summary>One arrowhead in shape-local coordinates.</summary>
/// <param name="Tip">The arrow endpoint. Nothing is painted beyond it.</param>
/// <param name="Back">Unit vector from the tip along the head axis toward the shaft.</param>
/// <param name="Left">Outer base corner on the first side.</param>
/// <param name="Right">Outer base corner on the second side.</param>
/// <param name="Inner">The vertex of an open head's stroked wings, or the notch of a pointy dart.</param>
/// <param name="LeftWing">Rear centre of the first stroked wing; the base corner for a dart.</param>
/// <param name="RightWing">Rear centre of the second stroked wing; the base corner for a dart.</param>
/// <param name="Join">Where the shaft ends inside the head.</param>
/// <param name="ShoulderHalfWidth">Half-width of the shaft at the join.</param>
/// <param name="Open">True for stroked Standard and Curved wings, false for a filled Pointy dart.</param>
public readonly record struct ArrowHead(
    Point2 Tip,
    Vector2 Back,
    Point2 Left,
    Point2 Right,
    Point2 Inner,
    Point2 LeftWing,
    Point2 RightWing,
    Point2 Join,
    float ShoulderHalfWidth,
    bool Open );

/// <summary>The visible shaft as a quadratic segment; straight styles keep the control point on the chord.</summary>
public readonly record struct ArrowShaft(
    Point2 Start,
    Point2 Control,
    Point2 End,
    float StartHalfWidth,
    float EndHalfWidth,
    bool StartJoined,
    bool EndJoined,
    bool Curved );

/// <summary>
/// Arrowhead sizing shared by painting, hit testing and bounds. The stored head length is a minimum: the head grows to
/// three times the stroke width, is capped at 30% of the chord, and its base never becomes narrower than the shaft.
/// </summary>
public static class ArrowHeadGeometry
{
    public const float LengthPerWidth = 3;

    public const float ShortArrowFraction = 0.3f;

    public const float MinimumHalfBasePerWidth = 0.6f;

    public const float ShaftJoin = 0.9f;

    public const float DartNotch = 0.55f;

    public const float TailTaper = 0.25f;

    public const float MinimumTailHalfWidth = 0.55f;

    public static float EffectiveLength( ArrowShape arrow ) => MathF.Max( arrow.HeadLength, LengthPerWidth * arrow.Style.Width );

    public static float Length( ArrowShape arrow ) =>
        MathF.Min( EffectiveLength( arrow ), (arrow.End - arrow.Start).Length * ShortArrowFraction );

    public static ArrowHead? EndHead( ArrowShape arrow ) => arrow.Heads is ArrowHeads.End or ArrowHeads.Both ? Head( arrow, true ) : null;

    public static ArrowHead? StartHead( ArrowShape arrow ) => arrow.Heads is ArrowHeads.Start or ArrowHeads.Both ? Head( arrow, false ) : null;

    private static ArrowHead? Head( ArrowShape arrow, bool atEnd )
    {
        var length = Length( arrow );
        var width = arrow.Style.Width;
        var radians = arrow.HeadAngle * MathF.PI / 180;
        var depth = length * MathF.Cos( radians );
        var halfBase = MathF.Max( length * MathF.Sin( radians ), MinimumHalfBasePerWidth * width );
        if ( !(depth > 0) || !(halfBase > 0) )
        {
            return null;
        }

        // Open wings are stroked inside their outer edges, so the mitred point lands on the tip and the shaft ends on
        // the wing vertex. A dart keeps its notch at 0.55 of the head length; its shaft joins there or at 0.9 of the depth.
        var slant = MathF.Sqrt( depth * depth + halfBase * halfBase );
        var open = arrow.ArrowStyle != ArrowStyle.Pointy;
        var inner = open ? width / 2 * slant / halfBase : DartNotch * length;
        var join = open ? inner : MathF.Min( inner, ShaftJoin * depth );
        var shoulder = open ? width / 2 : MathF.Min( width / 2, ShaftJoin * join * halfBase / depth );

        // A curved head is aimed at the arc point where its shaft ends, so a thick shaft meets it square.
        var tip = atEnd ? arrow.End : arrow.Start;
        var toward = atEnd ? arrow.Start : arrow.End;
        if ( arrow.ArrowStyle == ArrowStyle.Curved )
        {
            var parameter = join > 0 ? Parameter( arrow, atEnd, join ) : float.NaN;
            toward = float.IsNaN( parameter ) ? ArrowCurveGeometry.Control( arrow ) : ArrowCurveGeometry.Point( arrow, parameter );
        }

        var axis = toward - tip;
        var axisLength = axis.Length;
        if ( !(axisLength > 0) )
        {
            return null;
        }

        var back = axis * (1 / axisLength);
        var side = new Vector2( back.Y, -back.X );
        var left = tip + back * depth + side * halfBase;
        var right = tip + back * depth + side * -halfBase;
        var inset = width / 2 / slant;
        var leftWing = open ? left + (back * halfBase + side * -depth) * inset : left;
        var rightWing = open ? right + (back * halfBase + side * depth) * inset : right;

        return new( tip, back, left, right, tip + back * inner, leftWing,
            rightWing, tip + back * join, shoulder, open );
    }

    public static ArrowShaft Shaft( ArrowShape arrow )
    {
        var startHead = StartHead( arrow );
        var endHead = EndHead( arrow );
        var curved = arrow.ArrowStyle == ArrowStyle.Curved;
        Point2 start;
        Point2 control;
        Point2 end;
        if ( curved )
        {
            var curve = ArrowCurveGeometry.Control( arrow );
            var from = startHead is { } first ? Parameter( arrow, false, (first.Join - first.Tip).Length ) : 0;
            var to = endHead is { } last ? Parameter( arrow, true, (last.Join - last.Tip).Length ) : 1;
            if ( float.IsNaN( from ) || float.IsNaN( to ) || from > to )
            {
                return Covered( ArrowCurveGeometry.Point( arrow, 0.5f ) );
            }

            start = Blossom( arrow.Start, curve, arrow.End, from, from );
            control = Blossom( arrow.Start, curve, arrow.End, from, to );
            end = Blossom( arrow.Start, curve, arrow.End, to, to );
        }
        else
        {
            start = startHead?.Join ?? arrow.Start;
            end = endHead?.Join ?? arrow.End;
            var chord = arrow.End - arrow.Start;
            var span = end - start;
            if ( span.X * chord.X + span.Y * chord.Y < 0 )
            {
                return Covered( start + span * 0.5f );
            }

            control = start + (end - start) * 0.5f;
        }

        var half = arrow.Style.Width / 2;
        var startHalf = startHead?.ShoulderHalfWidth ?? half;
        var endHalf = endHead?.ShoulderHalfWidth ?? half;
        if ( arrow.ArrowStyle == ArrowStyle.Pointy && (startHead is null) != (endHead is null) )
        {
            var shoulder = startHead?.ShoulderHalfWidth ?? endHead!.Value.ShoulderHalfWidth;
            var tail = MathF.Min( MathF.Max( shoulder * TailTaper, MinimumTailHalfWidth ), shoulder );
            startHalf = startHead is null ? tail : shoulder;
            endHalf = endHead is null ? tail : shoulder;
        }

        return new( start, control, end, startHalf, endHalf, startHead is not null,
            endHead is not null, curved );

        // On a very short thick arrow the heads reach past each other's joins (or a lone head past the tail)
        // and their solid centres already cover the chord, so no shaft or tail cap is painted.
        static ArrowShaft Covered( Point2 point ) => new( point, point, point, 0, 0, true,
            true, false );
    }

    public static ImmutableArray<Point2> Samples( ArrowShaft shaft )
    {
        if ( !shaft.Curved )
        {
            return [shaft.Start, shaft.End];
        }

        // One sample per 8 px of chord, 12 to 64 segments, as for the whole arc.
        var segments = Math.Clamp( ( int ) MathF.Ceiling( (shaft.End - shaft.Start).Length / 8 ), 12, 64 );

        return
        [
            .. Enumerable
                .Range( 0, segments + 1 )
                .Select( index => Blossom( shaft.Start, shaft.Control, shaft.End, ( float ) index / segments, ( float ) index / segments ) )
        ];
    }

    internal static bool HitsShaft( ArrowShape arrow, ArrowShaft shaft, Point2 point, float tolerance )
    {
        if ( shaft.Start == shaft.End && (shaft is { StartJoined: true } or { EndJoined: true }) )
        {
            return false;
        }

        if ( arrow.ArrowStyle != ArrowStyle.Pointy || shaft.Start == shaft.End )
        {
            return Geometry.PolylineHit( Samples( shaft ), point, tolerance + MathF.Max( shaft.StartHalfWidth, shaft.EndHalfWidth ) );
        }

        var direction = shaft.End - shaft.Start;
        var normal = new Vector2( -direction.Y, direction.X ) * (1 / direction.Length);

        return Quadrilateral( point, tolerance, shaft.Start + normal * shaft.StartHalfWidth, shaft.End + normal * shaft.EndHalfWidth,
            shaft.End + normal * -shaft.EndHalfWidth, shaft.Start + normal * -shaft.StartHalfWidth );
    }

    internal static bool HitsHead( ArrowHead head, Point2 point, float tolerance, float width )
    {
        if ( !head.Open )
        {
            return Quadrilateral( point, tolerance, head.Tip, head.Right, head.Inner, head.Left );
        }

        var reach = tolerance + width / 2;
        if ( Geometry.SegmentDistance( point, head.LeftWing, head.Inner ) <= reach || Geometry.SegmentDistance( point, head.Inner, head.RightWing ) <= reach )
        {
            return true;
        }

        // The mitre between the wings' outer edges and the tip is the only area the round wing strokes leave out.
        var left = head.Inner + (head.Left - head.LeftWing);
        var right = head.Inner + (head.Right - head.RightWing);

        return Quadrilateral( point, tolerance, head.Tip, left, head.Inner, right );
    }

    /// <summary>Tests a quadrilateral split along its a–c diagonal, which must lie inside it (true for a dart's tip–notch line).</summary>
    private static bool Quadrilateral( Point2 point, float tolerance, Point2 a, Point2 b, Point2 c, Point2 d )
    {
        if ( Triangle( a, b, c, point ) || Triangle( a, c, d, point ) )
        {
            return true;
        }

        return tolerance > 0 &&
               (Geometry.SegmentDistance( point, a, b ) <= tolerance ||
                Geometry.SegmentDistance( point, b, c ) <= tolerance ||
                Geometry.SegmentDistance( point, c, d ) <= tolerance ||
                Geometry.SegmentDistance( point, d, a ) <= tolerance);
    }

    private static bool Triangle( Point2 a, Point2 b, Point2 c, Point2 point )
    {
        static double Cross( Point2 start, Point2 end, Point2 probe ) =>
            (end.X - ( double ) start.X) * (probe.Y - start.Y) - (end.Y - ( double ) start.Y) * (probe.X - start.X);

        if ( Math.Abs( Cross( a, b, c ) ) < 0.0001 )
        {
            return false;
        }

        var first = Cross( a, b, point );
        var second = Cross( b, c, point );
        var third = Cross( c, a, point );

        return first >= 0 && second >= 0 && third >= 0 || first <= 0 && second <= 0 && third <= 0;
    }

    /// <summary>The curve parameter whose point lies <paramref name="distance"/> from the start or end tip, or NaN when the arc is too short.</summary>
    private static float Parameter( ArrowShape arrow, bool fromEnd, float distance )
    {
        var anchor = fromEnd ? arrow.End : arrow.Start;
        var low = 0f;
        var high = 1f;
        for ( var step = 0; step < 32; step++ )
        {
            var middle = (low + high) / 2;
            var inside = (ArrowCurveGeometry.Point( arrow, middle ) - anchor).Length < distance;
            if ( inside == fromEnd )
            {
                high = middle;
            }
            else
            {
                low = middle;
            }
        }

        var parameter = (low + high) / 2;
        var reached = (ArrowCurveGeometry.Point( arrow, parameter ) - anchor).Length;

        return MathF.Abs( reached - distance ) <= 0.01f ? parameter : float.NaN;
    }

    /// <summary>The quadratic blossom: (u, u) is a curve point and (u, v) is the control point of the segment from u to v.</summary>
    private static Point2 Blossom( Point2 start, Point2 control, Point2 end, float u, float v )
    {
        var controlWeight = (1 - u) * v + u * (1 - v);
        var endWeight = u * v;

        return start + (control - start) * controlWeight + (end - start) * endWeight;
    }
}
