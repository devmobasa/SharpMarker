using SharpMarker.Domain;

namespace SharpMarker.Interaction.Tools.ShapeRecognition;

public static partial class ShapeRecognizer
{
    private static Fit? Rectangle( DPoint[] path, Box box, double length, StrokeShape ink, int level )
    {
        var shorter = Math.Min( box.Width, box.Height );
        var perimeter = 2 * (box.Width + box.Height);
        if ( box.Diameter / shorter > 5 || length < perimeter * (0.8 - 0.04 * level) || length > perimeter * (1.25 + 0.08 * level) )
        {
            return null;
        }

        var errors = path
            .Select( point => Math.Min( Math.Min( Math.Abs( point.X - box.Left ), Math.Abs( point.X - box.Left - box.Width ) ),
                                  Math.Min( Math.Abs( point.Y - box.Top ), Math.Abs( point.Y - box.Top - box.Height ) ) ) /
                              shorter )
            .ToArray( );

        var mean = errors.Average( );
        if ( mean > 0.035 + 0.02 * level || errors.Max( ) > 0.13 + 0.035 * level )
        {
            return null;
        }

        var corners = new DPoint[]
        {
            new( box.Left, box.Top ), new( box.Left + box.Width, box.Top ), new( box.Left + box.Width, box.Top + box.Height ),
            new( box.Left, box.Top + box.Height )
        };

        if ( corners.Any( corner => path.Min( point => (point - corner).Length ) > shorter * (0.12 + 0.04 * level) ) )
        {
            return null;
        }

        return RectangleFit( ink, box.Left, box.Top, box.Width, box.Height, mean );
    }

    private static Fit RectangleFit( StrokeShape ink, double left, double top, double width, double height, double error ) => new(
        new RectangleShape
        {
            Id = ink.Id,
            Placement = At( ink, new( Math.Round( left, MidpointRounding.AwayFromZero ), Math.Round( top, MidpointRounding.AwayFromZero ) ) ),
            Style = ink.Style,
            Size = new( ( float ) Math.Round( width, MidpointRounding.AwayFromZero ), ( float ) Math.Round( height, MidpointRounding.AwayFromZero ) )
        }, error );

    private static Fit? RoughRectangle( DPoint[] path, Box box, StrokeShape ink, int level )
    {
        var samples = ResampleClosed( path );
        var corners = new DPoint[] { new( -1, -1 ), new( 1, -1 ), new( 1, 1 ), new( -1, 1 ) }
            .Select( direction => Farthest( samples, point => direction.X * point.X + direction.Y * point.Y ) )
            .ToArray( );

        if ( FitSides( samples, corners ) is not { } fit || fit.Lines.Length != 4 )
        {
            return null;
        }

        var maxLean = Math.Tan( (12 + 4 * level) * Math.PI / 180 );
        var horizontal = fit
            .Lines.Select( line => Math.Abs( line.Direction.Y ) <= Math.Abs( line.Direction.X ) )
            .ToArray( );

        if ( Enumerable
                 .Range( 0, 4 )
                 .Any( index => horizontal[index] == horizontal[(index + 1) % 4] ) ||
             fit.Lines.Any( line =>
                 Math.Min( Math.Abs( line.Direction.X ), Math.Abs( line.Direction.Y ) ) >
                 Math.Max( Math.Abs( line.Direction.X ), Math.Abs( line.Direction.Y ) ) * maxLean ) )
        {
            return null;
        }

        if ( FitError( path, box, fit, level ) is not { } error )
        {
            return null;
        }

        var xs = fit
            .Lines.Where( ( _, index ) => !horizontal[index] )
            .Select( line => line.Origin.X )
            .ToArray( );

        var ys = fit
            .Lines.Where( ( _, index ) => horizontal[index] )
            .Select( line => line.Origin.Y )
            .ToArray( );

        return RectangleFit( ink, xs.Min( ), ys.Min( ), xs.Max( ) - xs.Min( ), ys.Max( ) - ys.Min( ), error );
    }

    private static double? FitError( DPoint[] path, Box box, SidedFit fit, int level )
    {
        var perimeter = fit.SideLengths.Sum( );
        var length = ResampledLength( path ) + (path[^1] - path[0]).Length;
        if ( length < perimeter * (0.85 - 0.03 * level) || length > perimeter * (1.25 + 0.08 * level) || !fit.CornersDrawn( 0.06 + 0.02 * level ) )
        {
            return null;
        }

        var (mean, worst) = fit.Deviation( Math.Min( box.Width, box.Height ) );

        return mean <= 0.035 + 0.02 * level && worst <= 0.13 + 0.035 * level ? mean : null;
    }

    private static Fit? Triangle( DPoint[] path, Box box, StrokeShape ink, int level )
    {
        var samples = ResampleClosed( path );
        var centroid = new DPoint( samples.Sum( point => point.X / samples.Length ), samples.Sum( point => point.Y / samples.Length ) );
        var a = Farthest( samples, point => (point - centroid).Length );
        var b = Farthest( samples, point => (point - samples[a]).Length );

        int Widen( int first, int last ) => Farthest( samples, point => Math.Abs( Cross( samples[last] - samples[first], point - samples[first] ) ) );

        var c = Widen( a, b );
        for ( var pass = 0; pass < 2; pass++ )
        {
            a = Widen( b, c );
            b = Widen( c, a );
            c = Widen( a, b );
        }

        if ( FitSides( samples, [a, b, c] ) is not { } fit || fit.Vertices.Length != 3 )
        {
            return null;
        }

        var longest = fit.SideLengths.Max( );
        if ( Math.Abs( Cross( fit.Vertices[1] - fit.Vertices[0], fit.Vertices[2] - fit.Vertices[0] ) ) < 0.15 * longest * longest ||
             FitError( path, box, fit, level ) is not { } error )
        {
            return null;
        }

        var vertices = LevelEdges( fit.Vertices );

        return new( new PolygonShape
        {
            Id = ink.Id,
            Placement = ink.Placement,
            Style = ink.Style,
            Generator = new( PolygonGeneratorKind.Triangle ),
            Vertices = [.. vertices.Select( point => point.Rounded )]
        }, error );
    }

    private static DPoint[] LevelEdges( DPoint[] vertices )
    {
        int? Flattest( bool horizontal )
        {
            var options = Enumerable
                .Range( 0, 3 )
                .Select( side =>
                {
                    var delta = vertices[(side + 1) % 3] - vertices[side];

                    return (side, tilt: Math.Abs( horizontal ? delta.Y : delta.X ) / delta.Length);
                } )
                .OrderBy( item => item.tilt )
                .First( );

            return options.tilt <= 0.12 ? options.side : null;
        }

        var h = Flattest( true );
        var v = Flattest( false );
        if ( h is { } horizontal )
        {
            var next = (horizontal + 1) % 3;
            var y = (vertices[horizontal].Y + vertices[next].Y) / 2;
            vertices[horizontal] = vertices[horizontal] with { Y = y };
            vertices[next] = vertices[next] with { Y = y };
        }

        if ( v is { } vertical )
        {
            var next = (vertical + 1) % 3;
            var x = (vertices[vertical].X + vertices[next].X) / 2;
            vertices[vertical] = vertices[vertical] with { X = x };
            vertices[next] = vertices[next] with { X = x };
        }

        return vertices;
    }
}
