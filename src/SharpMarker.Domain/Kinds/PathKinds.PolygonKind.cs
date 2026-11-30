using System.Collections.Immutable;

namespace SharpMarker.Domain.Kinds;

public sealed class PolygonKind( ) : ShapeKind<PolygonShape>( DrawingKindNames.Polygon,
    ShapeCapabilities.Resize | ShapeCapabilities.Rotate | ShapeCapabilities.Recolor | ShapeCapabilities.Fill | ShapeCapabilities.Vertices )
{
    protected override bool WithinEditingRange( PolygonShape shape ) => !shape.Vertices.IsDefault && shape.Vertices.All( Coordinate.Editable );

    protected override string Name( PolygonShape shape ) => shape.Generator.Kind switch
    {
        PolygonGeneratorKind.Triangle => DomainText.Captions.Triangle,
        PolygonGeneratorKind.Parallelogram => DomainText.Captions.Parallelogram,
        PolygonGeneratorKind.Rhombus => DomainText.Captions.Rhombus,
        PolygonGeneratorKind.Freeform => DomainText.Captions.FreeformPolygon,
        _ => DomainText.Captions.Polygon
    };

    protected override bool Equal( PolygonShape left, PolygonShape right ) => left
                                                                                  .Vertices.AsSpan( )
                                                                                  .SequenceEqual( right.Vertices.AsSpan( ) ) &&
                                                                              (left with { Vertices = right.Vertices }).Equals( right );

    protected override ShapeInspection Inspection( PolygonShape shape ) => new(
        shape.Vertices is { IsDefault: false, Length: >= 3 } &&
        Enum.IsDefined( shape.Generator.Kind ) &&
        float.IsFinite( shape.Generator.Skew ) &&
        shape.Generator.Sides is >= 3 and <= 12, [] );

    protected override Rect2 Bounds( PolygonShape shape, ShapeContext context ) => Geometry.Bounds( shape.Vertices.AsSpan( ) );

    protected override bool Hit( PolygonShape shape, Point2 point, float tolerance, ShapeContext context )
    {
        var vertices = shape.Vertices;
        if ( vertices.IsDefaultOrEmpty )
        {
            return false;
        }

        var winding = 0;
        for ( int i = 0, j = vertices.Length - 1; i < vertices.Length; j = i++ )
        {
            var a = vertices[i];
            var b = vertices[j];
            if ( Geometry.SegmentDistance( point, a, b ) <= tolerance + shape.Style.Width / 2 )
            {
                return true;
            }

            var cross = (b.X - ( double ) a.X) * (point.Y - a.Y) - (point.X - ( double ) a.X) * (b.Y - a.Y);
            if ( a.Y <= point.Y && b.Y > point.Y && cross > 0 )
            {
                winding++;
            }
            else if ( a.Y > point.Y && b.Y <= point.Y && cross < 0 )
            {
                winding--;
            }
        }

        return shape.Style.Fill is not null && winding != 0;
    }

    protected override PolygonShape ResizeGeometry( PolygonShape shape, Rect2 from, Rect2 to ) => shape with
    {
        Vertices = ImmutableArray.CreateRange( shape.Vertices, static ( point, frame ) => Map( point, frame.From, frame.To ), (From: from, To: to) )
    };

    /// <summary>A triangle's corners onto the paper; other polygons stay as drawn.</summary>
    protected override PolygonShape Snapped( PolygonShape shape, PaperLattice lattice, (Point2 Start, Point2 End) drawn ) =>
        lattice.Triangle( shape.Placement.Origin, shape.Vertices ) is { } vertices ? shape with { Vertices = vertices } : shape;

    protected override IEnumerable<PropertySpec> SpecificProperties( PolygonShape shape ) => shape.Generator.Kind == PolygonGeneratorKind.Regular
        ? [Number( DrawingPropertyNames.Sides, DomainText.Captions.Sides, shape.Generator.Sides, 3, 12 )]
        : [];

    protected override PolygonShape SetSpecific( PolygonShape shape, string id, PropertyValue value )
    {
        if ( id != DrawingPropertyNames.Sides )
        {
            return base.SetSpecific( shape, id, value );
        }

        var sides = (( PropertyValue.Number ) value).Value;
        if ( sides != MathF.Round( sides ) )
        {
            return shape;
        }

        var center = new Point2( ( float ) shape.Vertices.Average( point => ( double ) point.X ),
            ( float ) shape.Vertices.Average( point => ( double ) point.Y ) );

        var radius = ( float ) shape.Vertices.Average( point => ( double ) (point - center).Length );
        var circle = new Rect2( center.X - radius, center.Y - radius, center.X + radius, center.Y + radius );

        return shape with { Generator = shape.Generator with { Sides = ( int ) sides }, Vertices = PolygonGeneratorGeometry.Regular( circle, ( int ) sides ) };
    }

    public override IReadOnlyList<HandleSpec> Handles( Shape shape, ShapeContext context )
    {
        var polygon = ( PolygonShape ) shape;
        if ( polygon.Generator.Kind == PolygonGeneratorKind.Parallelogram )
        {
            return [new( new( LocalNames.Skew ), new( (polygon.Vertices[0].X + polygon.Vertices[1].X) / 2, polygon.Vertices[0].Y ) )];
        }

        return polygon.Generator.Kind != PolygonGeneratorKind.Freeform
            ? []
            : polygon
                .Vertices.Select( ( point, index ) => new HandleSpec( new( LocalNames.Vertex + index ), point ) )
                .ToArray( );
    }

    public override Shape RemoveHandle( Shape shape, HandleId handle, ShapeContext context )
    {
        var polygon = ( PolygonShape ) shape;
        if ( polygon.Generator.Kind != PolygonGeneratorKind.Freeform ||
             polygon.Vertices.Length <= 3 ||
             !handle.Value.StartsWith( ProtocolNames.Vertex, StringComparison.Ordinal ) ||
             !int.TryParse( handle.Value[ProtocolNames.Vertex.Length..], out var index ) ||
             index < 0 ||
             index >= polygon.Vertices.Length )
        {
            return polygon;
        }

        var points = polygon.Vertices.RemoveAt( index );
        if ( !PolygonGeneratorGeometry.NonCollinear( points ) )
        {
            return polygon;
        }

        var changed = polygon with { Vertices = points };

        return ShapeTransforms.ApplyLocalChange( polygon, changed, Bounds( polygon, context ), Bounds( changed, context ) );
    }

    public override Shape MoveHandle( Shape shape, HandleId handle, Point2 point, HandleOptions options, ShapeContext context )
    {
        if ( !Coordinate.Editable( point ) )
        {
            return shape;
        }

        var polygon = ( PolygonShape ) shape;
        if ( handle.Value == LocalNames.Skew && polygon.Generator.Kind == PolygonGeneratorKind.Parallelogram )
        {
            var box = Bounds( polygon, context );
            var skew = Math.Clamp( 2 * (point.X - box.Center.X), -box.Width + 0.5f, box.Width - 0.5f );
            var changedSkew = polygon with
            {
                Generator = polygon.Generator with { Skew = skew },
                Vertices = PolygonGeneratorGeometry.Parallelogram( box, skew )
            };

            return ShapeTransforms.ApplyLocalChange( polygon, changedSkew, box, Bounds( changedSkew, context ) );
        }

        if ( !handle.Value.StartsWith( ProtocolNames.Vertex, StringComparison.Ordinal ) ||
             !int.TryParse( handle.Value[ProtocolNames.Vertex.Length..], out var index ) ||
             index < 0 ||
             index >= polygon.Vertices.Length )
        {
            throw new ArgumentException( "Unknown vertex.", nameof( handle ) );
        }

        var changed = polygon with { Vertices = polygon.Vertices.SetItem( index, point ), Generator = new( PolygonGeneratorKind.Freeform ) };

        return ShapeTransforms.ApplyLocalChange( polygon, changed, Bounds( polygon, context ), Bounds( changed, context ) );
    }
}

file static class LocalNames
{
    internal const string Skew = "skew";

    internal const string Vertex = "vertex:";
}
