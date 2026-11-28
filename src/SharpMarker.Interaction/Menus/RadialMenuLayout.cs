using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;

namespace SharpMarker.Interaction.Menus;

/// <summary>One choice on the radial menu's ring: a tool to choose, or a group whose tools open on the band outside it.</summary>
public sealed record RadialSlice( string Label, string Icon, string? Command, ImmutableArray<RadialSlice> Children )
{
    public bool Opens => !Children.IsDefaultOrEmpty;
}

public enum RadialPart
{
    None, Center, Tool, Child, Color, Size
}

public readonly record struct RadialHit( RadialPart Part, int Index = -1 );

/// <summary>
/// Wayscriber's radial menu, in logical pixels around its centre at full size (see <see cref="Fit"/>): a well that closes it, eight
/// tool wedges with the Pen at the top, a band where a group's tools open, the colour ring and, outermost, a size gauge across the
/// top. Angles turn clockwise from straight up, as the wedges are read.
/// </summary>
public static class RadialMenuLayout
{
    /// <summary>
    /// The rings' radii from the centre. Each ring starts where the one inside it ends, except the tool ring, which leaves a gap
    /// around the centre well.
    /// </summary>
    public const float CenterRadius = 30;

    public const float ToolRingInnerRadius = 40;

    public const float ToolRingOuterRadius = 104;

    public const float ChildBandOuterRadius = 150;

    public const float ColorRingOuterRadius = 176;

    public const float SizeGaugeOuterRadius = 192;

    /// <summary>How far the centre keeps from the output's edges, so the whole menu shows.</summary>
    public const float Margin = SizeGaugeOuterRadius + 4;

    /// <summary>How far a held press travels before its release picks, as a flick of Wayscriber's marking menu.</summary>
    public const float FlickDistance = 30;

    /// <summary>The angle each of a group's tools takes on its band, wider than its wedge so their names fit.</summary>
    public const float ChildAngle = 24 * MathF.PI / 180;

    public const float ToolWedgeAngle = MathF.PI / 4;

    /// <summary>The size gauge starts at the bottom left, at the smallest size, and sweeps 270° over the top.</summary>
    public const float SizeGaugeStartAngle = 1.25f * MathF.PI;

    public const float SizeGaugeSweepAngle = 1.5f * MathF.PI;

    /// <summary>The compass has eight fixed tool directions; captions come from the selected snapshot.</summary>
    public const int SliceCount = 8;

    /// <summary>
    /// The menu's scale: whole on an output that holds it, and shrunk evenly on a smaller one, so every part still shows and answers
    /// the pointer. Painting and hit testing both use it.
    /// </summary>
    public static float Fit( Size2 size ) => Math.Min( 1, Math.Min( size.Width, size.Height ) / (2 * Margin) );

    /// <summary>The centre for a press: at the press, moved in just enough that the whole menu, at its scale, shows.</summary>
    public static Point2 Place( Point2 press, Size2 size )
    {
        var margin = Margin * Fit( size );

        return new( Axis( press.X, size.Width, margin ), Axis( press.Y, size.Height, margin ) );
    }

    private static float Axis( float value, float extent, float margin ) => Math.Clamp( value, margin, Math.Max( margin, extent - margin ) );

    /// <summary>The direction from the centre to a point, from 0 straight up, turning clockwise to 2π.</summary>
    public static float Angle( Point2 center, Point2 point )
    {
        var angle = MathF.Atan2( point.X - center.X, center.Y - point.Y );

        return angle < 0 ? angle + 2 * MathF.PI : angle;
    }

    public static float Distance( Point2 center, Point2 point ) => MathF.Sqrt( (point.X - center.X) * (point.X - center.X) +
                                                                               (point.Y - center.Y) * (point.Y - center.Y) );

    /// <summary>The point at a distance from the centre in a direction.</summary>
    public static Point2 At( Point2 center, float angle, float radius ) =>
        new( center.X + radius * MathF.Sin( angle ), center.Y - radius * MathF.Cos( angle ) );

    /// <summary>The wedge a direction points into: wedge 0 is centred straight up.</summary>
    public static int ToolAt( float angle ) => ( int ) MathF.Floor( Normalize( angle + ToolWedgeAngle / 2 ) / ToolWedgeAngle ) % SliceCount;

    public static (float Start, float Sweep) ToolArc( int index ) => (index * ToolWedgeAngle - ToolWedgeAngle / 2, ToolWedgeAngle);

    /// <summary>A group's tools, centred on its wedge, the first at its counter-clockwise end.</summary>
    public static (float Start, float Sweep) ChildArc( int parent, int child, int count ) =>
        (parent * ToolWedgeAngle - count * ChildAngle / 2 + child * ChildAngle, ChildAngle);

    /// <summary>Whether a direction falls within the arc a group's tools take, which reaches past its own wedge.</summary>
    public static bool Spans( int parent, float angle, int count )
    {
        return Normalize( angle -
                          ChildArc( parent, 0, count )
                              .Start ) <
               count * ChildAngle;
    }

    /// <summary>The colours share the ring evenly, the first centred straight up.</summary>
    public static (float Start, float Sweep) ColorArc( int index, int count ) =>
        (index * 2 * MathF.PI / count - MathF.PI / count, 2 * MathF.PI / count);

    /// <summary>A direction on the size gauge as a fraction of its sweep; the gap at the bottom snaps to the nearer end.</summary>
    public static float SizeFraction( float angle )
    {
        var along = Normalize( angle - SizeGaugeStartAngle );

        return along <= SizeGaugeSweepAngle ? along / SizeGaugeSweepAngle : along < SizeGaugeSweepAngle + (2 * MathF.PI - SizeGaugeSweepAngle) / 2 ? 1 : 0;
    }

    public static float SizeAngle( float fraction ) => Normalize( SizeGaugeStartAngle + Math.Clamp( fraction, 0, 1 ) * SizeGaugeSweepAngle );

    /// <summary>What lies under a point of the menu at a scale: the centre, a tool, one of the open group's tools, a colour or the size gauge.</summary>
    public static RadialHit HitTest( Point2 center, Point2 point, int? expanded, int colors, ImmutableArray<RadialSlice> slices, float scale = 1 )
    {
        var distance = Distance( center, point ) / scale;
        var angle = Angle( center, point );
        if ( distance <= CenterRadius )
        {
            return new( RadialPart.Center );
        }

        if ( distance is >= ToolRingInnerRadius and <= ToolRingOuterRadius )
        {
            return new( RadialPart.Tool, ToolAt( angle ) );
        }

        if ( distance is > ToolRingOuterRadius and <= ChildBandOuterRadius && expanded is { } parent && Spans( parent, angle, slices[parent].Children.Length ) )
        {
            var count = slices[parent].Children.Length;
            var along = Normalize( angle -
                                   ChildArc( parent, 0, count )
                                       .Start );

            return new( RadialPart.Child, Math.Min( count - 1, ( int ) (along / ChildAngle) ) );
        }

        if ( distance is > ChildBandOuterRadius and <= ColorRingOuterRadius && colors > 0 )
        {
            return new( RadialPart.Color, ( int ) MathF.Floor( Normalize( angle + MathF.PI / colors ) / (2 * MathF.PI / colors) ) % colors );
        }

        if ( distance is > ColorRingOuterRadius and <= SizeGaugeOuterRadius && Normalize( angle - SizeGaugeStartAngle ) <= SizeGaugeSweepAngle )
        {
            return new( RadialPart.Size );
        }

        return new( RadialPart.None );
    }

    public static float Normalize( float angle )
    {
        var turn = 2 * MathF.PI;
        var value = angle % turn;

        return value < 0 ? value + turn : value;
    }
}
