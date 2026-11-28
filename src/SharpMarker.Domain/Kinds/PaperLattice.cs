using System.Collections.Immutable;

namespace SharpMarker.Domain.Kinds;

/// <summary>
/// Where a board's paper puts a shape drawn near it, as Wayscriber's Shape Pen does, in the board's own units from its origin, where the paper
/// is drawn: a level or upright line onto the nearest line that way, and on isometric paper a line at 30° onto the nearest line at that
/// angle; a box's edges each onto the nearest line; a triangle's corners each onto the nearest lines, or onto the nearest point of isometric
/// paper. Only what lies within 15% of the spacing, kept between 4 and 8, moves, so a shape drawn between the paper's lines stays where it
/// was drawn. A line moves whole or not at all, and a snap that would flatten a shape is not made. Squared and dotted paper put shapes on
/// lines both ways, ruled paper only on level ones, and isometric paper, lined or dotted, leaves boxes as drawn. Positions are exact, not
/// whole pixels, so a shape lies on the paper at any zoom.
/// </summary>
public sealed class PaperLattice
{
    private static readonly double Column = Math.Sqrt( 3 ) / 2;

    /// <summary>An isometric paper's lines at 30° each way, as slopes.</summary>
    private static readonly double[] Slants = [-1 / Math.Sqrt( 3 ), 1 / Math.Sqrt( 3 )];

    /// <summary>The distance between upright lines, or none.</summary>
    private readonly double? _across;

    /// <summary>The distance between level lines, or none.</summary>
    private readonly double? _down;

    private readonly bool _isometric;

    private readonly double _spacing;

    private readonly double _margin;

    private PaperLattice( double? across, double? down, bool isometric, double spacing )
    {
        _across = across;
        _down = down;
        _isometric = isometric;
        _spacing = spacing;
        _margin = Math.Clamp( 0.15 * spacing, 4, 8 );
    }

    /// <summary>Where <paramref name="paper"/> puts shapes, or none for plain paper.</summary>
    public static PaperLattice? For( Paper paper ) => paper.Kind switch
    {
        PaperKind.Grid or PaperKind.Dots => new( paper.Spacing, paper.Spacing, false, paper.Spacing ),
        PaperKind.Lines => new( null, paper.Spacing, false, paper.Spacing ),
        PaperKind.IsometricLines or PaperKind.IsometricDots => new( Column * paper.Spacing, null, true, paper.Spacing ),
        _ => null
    };

    /// <summary>
    /// The ends of a line drawn from <paramref name="start"/> to <paramref name="end"/>, given from <paramref name="origin"/>: a level line onto
    /// the nearest level line, an upright one onto the nearest upright line, or on isometric paper a line at about 30° onto the nearest line at
    /// exactly that angle, its ends kept where they were along it; both ends must be near the same line, else none.
    /// </summary>
    public (Point2 Start, Point2 End)? Line( Point2 origin, Point2 start, Point2 end )
    {
        var from = (X: ( double ) origin.X + start.X, Y: ( double ) origin.Y + start.Y);
        var to = (X: ( double ) origin.X + end.X, Y: ( double ) origin.Y + end.Y);
        var (dx, dy) = (to.X - from.X, to.Y - from.Y);
        var chord = Math.Sqrt( dx * dx + dy * dy );
        if ( Math.Abs( dy ) <= chord * 0.12 )
        {
            return Shared( from.Y, to.Y, _down ) is { } y ? (Local( origin, from.X, y ), Local( origin, to.X, y )) : null;
        }

        if ( Math.Abs( dx ) <= chord * 0.12 )
        {
            return Shared( from.X, to.X, _across ) is { } x ? (Local( origin, x, from.Y ), Local( origin, x, to.Y )) : null;
        }

        if ( !_isometric )
        {
            return null;
        }

        foreach ( var slope in Slants )
        {
            if ( Math.Abs( dy - slope * dx ) / Math.Sqrt( 1 + slope * slope ) > chord * 0.12 )
            {
                continue;
            }

            // Lines at this angle cross the upright through the origin one spacing apart.
            return Shared( from.Y - slope * from.X, to.Y - slope * to.X, _spacing ) is { } crossing
                ? (Local( origin, from.X, slope * from.X + crossing ), Local( origin, to.X, slope * to.X + crossing ))
                : null;
        }

        return null;
    }

    /// <summary>
    /// A box's edges each onto the nearest line, its top left corner at <paramref name="origin"/>; an axis whose edges would meet or cross is
    /// kept as drawn. Isometric paper leaves a box as drawn: none.
    /// </summary>
    public (Point2 Origin, Size2 Size)? Box( Point2 origin, Size2 size )
    {
        if ( _isometric )
        {
            return null;
        }

        var (left, width) = Span( origin.X, size.Width, _across );
        var (top, height) = Span( origin.Y, size.Height, _down );

        return (new( ( float ) left, ( float ) top ), new( ( float ) width, ( float ) height ));
    }

    /// <summary>
    /// A triangle's corners, given from <paramref name="origin"/>, each onto the nearest lines, or the nearest isometric point; none when that
    /// would leave it less than half as large.
    /// </summary>
    public ImmutableArray<Point2>? Triangle( Point2 origin, ImmutableArray<Point2> corners )
    {
        if ( corners.Length != 3 )
        {
            return null;
        }

        var drawn = corners
            .Select( corner => (X: ( double ) origin.X + corner.X, Y: ( double ) origin.Y + corner.Y) )
            .ToArray( );

        var snapped = drawn
            .Select( corner =>
                _isometric ? IsometricPoint( corner ) ?? corner : (X: Nearest( corner.X, _across ) ?? corner.X, Y: Nearest( corner.Y, _down ) ?? corner.Y) )
            .ToArray( );

        if ( 2 * Area( snapped ) < Area( drawn ) )
        {
            return null;
        }

        return [.. snapped.Select( corner => Local( origin, corner.X, corner.Y ) )];
    }

    /// <summary>The line <paramref name="step"/> apart nearest both values, when both are within the margin of it.</summary>
    private double? Shared( double first, double second, double? step )
    {
        if ( step is not { } spacing )
        {
            return null;
        }

        var line = Math.Round( (first + second) / 2 / spacing, MidpointRounding.AwayFromZero ) * spacing;

        return Math.Abs( first - line ) <= _margin && Math.Abs( second - line ) <= _margin ? line : null;
    }

    /// <summary>The line <paramref name="step"/> apart nearest a value, when it is within the margin of it.</summary>
    private double? Nearest( double value, double? step )
    {
        if ( step is not { } spacing )
        {
            return null;
        }

        var line = Math.Round( value / spacing, MidpointRounding.AwayFromZero ) * spacing;

        return Math.Abs( value - line ) <= _margin ? line : null;
    }

    private (double Low, double Length) Span( double low, double length, double? step )
    {
        var from = Nearest( low, step ) ?? low;
        var to = Nearest( low + length, step ) ?? low + length;

        return to > from ? (from, to - from) : (low, length);
    }

    /// <summary>
    /// The isometric point nearest <paramref name="point"/>, when within the margin: in columns <see cref="Column"/> spacings apart, every
    /// other one half a spacing lower, as the paper draws them.
    /// </summary>
    private (double X, double Y)? IsometricPoint( (double X, double Y) point )
    {
        var column = Column * _spacing;
        var first = ( long ) Math.Floor( point.X / column );
        (double X, double Y, double Distance)? nearest = null;
        for ( var index = first; index <= first + 1; index++ )
        {
            var shift = Math.Abs( index % 2 ) * _spacing / 2;
            var x = index * column;
            var y = Math.Round( (point.Y - shift) / _spacing, MidpointRounding.AwayFromZero ) * _spacing + shift;
            var distance = Math.Sqrt( (x - point.X) * (x - point.X) + (y - point.Y) * (y - point.Y) );
            if ( nearest is null || distance < nearest.Value.Distance )
            {
                nearest = (x, y, distance);
            }
        }

        return nearest!.Value.Distance <= _margin ? (nearest.Value.X, nearest.Value.Y) : null;
    }

    private static double Area( (double X, double Y)[] corners ) =>
        Math.Abs( (corners[1].X - corners[0].X) * (corners[2].Y - corners[0].Y) - (corners[1].Y - corners[0].Y) * (corners[2].X - corners[0].X) ) / 2;

    private static Point2 Local( Point2 origin, double x, double y ) => new( ( float ) (x - origin.X), ( float ) (y - origin.Y) );
}
