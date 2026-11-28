using System.Collections.Immutable;

namespace SharpMarker.Domain.Kinds;

/// <summary>A shape part way through being drawn, for a replay that lets each line draw itself along its path.</summary>
public static class ShapeReveal
{
    /// <summary>The shape with <paramref name="share"/> of its path drawn, from 0 to 1; none for a shape that has no path to follow.</summary>
    public static Shape? Part( Shape shape, float share ) => shape switch
    {
        StrokeShape stroke => Stroke( stroke, share ),
        LineShape line => Line( line, share ),
        _ => null
    };

    private static StrokeShape Stroke( StrokeShape stroke, float share )
    {
        var count = Math.Clamp( ( int ) MathF.Ceiling( stroke.Points.Length * share ), 1, stroke.Points.Length );
        var pressure = stroke.Pressure is { } widths ? widths[..Math.Min( count, widths.Length )] : ( ImmutableArray<float>? ) null;

        return stroke with { Points = stroke.Points[..count], Pressure = pressure };
    }

    private static LineShape Line( LineShape line, float share )
    {
        var x = line.Start.X + (line.End.X - line.Start.X) * share;
        var y = line.Start.Y + (line.End.Y - line.Start.Y) * share;

        return line with { End = new( x, y ) };
    }
}
