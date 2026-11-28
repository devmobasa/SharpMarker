using System.Collections.Immutable;

namespace SharpMarker.Domain.Kinds;

public abstract class ShapeKind<T>( string name, ShapeCapabilities capabilities ) : IShapeKind where T : Shape
{
    public bool Equivalent( Shape left, Shape right ) => right is T other && Equal( ( T ) left, other );

    protected virtual bool Equal( T left, T right ) => left.Equals( right );

    public string TypeName => name;

    public Type ShapeType => typeof( T );

    public ShapeCapabilities Capabilities => capabilities;

    public string DisplayName( Shape shape ) => Name( ( T ) shape );

    protected virtual string Name( T shape ) => ShapeCaptions.For( name );

    public ShapeInspection Inspect( Shape shape, IReadOnlyDictionary<AssetId, AssetInfo> assets )
    {
        var result = Inspection( ( T ) shape, assets );

        return result with { Valid = result.Valid && WithinEditingRange( ( T ) shape ) };
    }

    protected virtual bool WithinEditingRange( T shape ) => true;

    public ImmutableArray<AssetId> Assets( Shape shape ) => References( ( T ) shape );

    /// <summary>The images the shape shows; most kinds show none.</summary>
    protected virtual ImmutableArray<AssetId> References( T shape ) => [];

    public Shape AssignPasteCounters( Shape shape, ref ShapeCounters counters ) => PasteCounters( ( T ) shape, ref counters );

    protected virtual T PasteCounters( T shape, ref ShapeCounters counters ) => shape;

    protected virtual ShapeInspection Inspection( T shape, IReadOnlyDictionary<AssetId, AssetInfo> assets ) => Inspection( shape );

    protected virtual ShapeInspection Inspection( T shape )
    {
        var valid = SpecificProperties( shape )
            .All( field => field.Value is not PropertyValue.Number number ||
                           float.IsFinite( number.Value ) && !(number.Value < field.Minimum) && !(number.Value > field.Maximum) );

        return new( valid, [] );
    }

    public Rect2 LocalBounds( Shape shape, ShapeContext context ) => Bounds( ( T ) shape, context );

    public bool HitTest( Shape shape, Point2 point, float tolerance, ShapeContext context ) => Hit( ( T ) shape, point, tolerance, context );

    public virtual bool Intersects( Shape shape, Rect2 worldBox, ShapeContext context ) =>
        RotatedIntersections.Box( Bounds( ( T ) shape, context ), shape.Placement, worldBox );

    public Shape Resize( Shape shape, Rect2 from, Rect2 to, ResizeOptions options, ShapeContext context )
    {
        if ( !Coordinate.Editable( from ) || !Coordinate.Editable( to ) || !Enum.IsDefined( options.FixedAnchor ) )
        {
            return shape;
        }

        var anchor = options.FixedAnchor;
        if ( options.KeepAspect && from is { Width: > 0, Height: > 0 } )
        {
            var scale = Math.Min( to.Width / ( double ) from.Width, to.Height / ( double ) from.Height );
            to = ShapeTransforms.AtAnchor( ShapeTransforms.Anchor( to, anchor ), ( float ) (from.Width * scale), ( float ) (from.Height * scale), anchor );
        }

        var resized = ResizeGeometry( ( T ) shape, from, to );
        var bounds = Bounds( resized, context );
        var worldAnchor = shape
            .Placement.Transform( from )
            .Transform( ShapeTransforms.Anchor( anchor == ResizeAnchor.Center ? to : from, anchor ) );

        var localAnchor = ShapeTransforms.Anchor( bounds, anchor );

        return ShapeTransforms.PlaceAnchor( resized, bounds, localAnchor, worldAnchor );
    }

    protected abstract Rect2 Bounds( T shape, ShapeContext context );

    protected abstract bool Hit( T shape, Point2 point, float tolerance, ShapeContext context );

    protected abstract T ResizeGeometry( T shape, Rect2 from, Rect2 to );

    public Shape SnapToPaper( Shape shape, Paper paper, (Point2 Start, Point2 End) drawn ) =>
        shape.Placement.Rotation == 0 && PaperLattice.For( paper ) is { } lattice ? Snapped( ( T ) shape, lattice, drawn ) : shape;

    /// <summary>
    /// The shape put on <paramref name="lattice"/>, upright, recognized from a stroke <paramref name="drawn"/> from its start to its end in the
    /// board's units; a kind with nothing to put there keeps it.
    /// </summary>
    protected virtual T Snapped( T shape, PaperLattice lattice, (Point2 Start, Point2 End) drawn ) => shape;

    public virtual IReadOnlyList<HandleSpec> Handles( Shape shape, ShapeContext context ) => [];

    public virtual Shape MoveHandle( Shape shape, HandleId handle, Point2 point, HandleOptions options, ShapeContext context ) =>
        throw new ArgumentException( "Unknown handle.", nameof( handle ) );

    public virtual Shape RemoveHandle( Shape shape, HandleId handle, ShapeContext context ) => shape;

    protected virtual IEnumerable<PropertySpec> SpecificProperties( T shape ) => [];

    protected virtual bool OpacityEditable( T shape ) => true;

    public PropertySchema Properties( Shape shape )
    {
        var fields = ImmutableArray.CreateBuilder<PropertySpec>( );
        if ( capabilities.HasFlag( ShapeCapabilities.Recolor ) )
        {
            fields.Add( new( new( DrawingPropertyNames.Stroke ), DomainText.Captions.Color, new PropertyValue.Color( shape.Style.Stroke ) ) );
            if ( !capabilities.HasFlag( ShapeCapabilities.Text ) )
            {
                fields.Add( new( new( DrawingPropertyNames.Width ), DomainText.Captions.Width, new PropertyValue.Number( shape.Style.Width ), 0.5f, 500 ) );
            }
        }

        if ( capabilities.HasFlag( ShapeCapabilities.Fill ) )
        {
            fields.Add( new( new( DrawingPropertyNames.Fill ), DomainText.Captions.Fill, new PropertyValue.Color( shape.Style.Fill ) ) );
        }

        if ( OpacityEditable( ( T ) shape ) )
        {
            fields.Add( new( new( DrawingPropertyNames.Opacity ), DomainText.Captions.Opacity, new PropertyValue.Number( shape.Style.Opacity ), 0, 1 ) );
        }

        if ( capabilities.HasFlag( ShapeCapabilities.Rotate ) )
        {
            fields.Add( Number( DrawingPropertyNames.Rotation, DomainText.Captions.Rotation,
                 ShapeTransforms.NormalizeAngle( shape.Placement.Rotation ) * 180 / MathF.PI, -180,
                180 ) );
        }

        fields.AddRange( SpecificProperties( ( T ) shape ) );

        return new( fields.ToImmutable( ) );
    }

    public Shape SetProperty( Shape shape, PropertyId id, PropertyValue value, ShapeContext context )
    {
        var field = Properties( shape )
                        .Fields.FirstOrDefault( field => field.Id == id ) ??
                    throw new ArgumentException( "Unknown property.", nameof( id ) );

        if ( field.Value.GetType( ) != value.GetType( ) )
        {
            throw new ArgumentException( "Wrong property type.", nameof( value ) );
        }

        if ( value is PropertyValue.Number number && (!Coordinate.Editable( number.Value ) || number.Value < field.Minimum || number.Value > field.Maximum) )
        {
            return shape;
        }

        if ( value is PropertyValue.Choice choice && !field.Choices.IsDefaultOrEmpty && !field.Choices.Any( option => option.Value == choice.Value ) )
        {
            return shape;
        }

        if ( id.Value == DrawingPropertyNames.Rotation )
        {
            return shape with { Placement = shape.Placement with { Rotation = (( PropertyValue.Number ) value).Value * MathF.PI / 180 } };
        }

        var changed = id.Value switch
        {
            DrawingPropertyNames.Stroke => shape with
            {
                Style = Recolored( shape.Style, (( PropertyValue.Color ) value).Value ?? throw new ArgumentException( "Stroke cannot be absent." ) )
            },
            DrawingPropertyNames.Fill => shape with { Style = shape.Style with { Fill = (( PropertyValue.Color ) value).Value } },
            DrawingPropertyNames.Width => shape with { Style = shape.Style with { Width = (( PropertyValue.Number ) value).Value } },
            DrawingPropertyNames.Opacity => shape with { Style = shape.Style with { Opacity = (( PropertyValue.Number ) value).Value } },
            _ => SetSpecific( ( T ) shape, id.Value, value )
        };

        if ( ReferenceEquals( changed, shape ) )
        {
            return shape;
        }

        return ShapeTransforms.ApplyLocalChange( shape, changed, Bounds( ( T ) shape, context ), Bounds( ( T ) changed, context ),
            FixedPoint( ( T ) shape, context ), FixedPoint( ( T ) changed, context ) );
    }

    /// <summary>The style after a new colour; a kind whose colour is more than its outline, such as the callout's badge, sets more.</summary>
    protected virtual Style Recolored( Style style, Rgba color ) => style with { Stroke = color };

    protected virtual Point2 FixedPoint( T shape, ShapeContext context ) => default;

    protected virtual T SetSpecific( T shape, string id,
         PropertyValue value ) => throw new ArgumentException( "Unknown property.", nameof( id ) );

    protected static Point2 Map( Point2 point, Rect2 from, Rect2 to ) => new(
        from.Width == 0 ? to.Center.X : to.Left + ( float ) ((point.X - ( double ) from.Left) * to.Width / from.Width),
        from.Height == 0 ? to.Center.Y : to.Top + ( float ) ((point.Y - ( double ) from.Top) * to.Height / from.Height) );

    protected static Rect2 Box( Size2 size ) => new( 0, 0, size.Width, size.Height );

    protected static PropertySpec Number( string id, string label, float value, float min, float max ) => new( new( id ), label,
        new PropertyValue.Number( value ), min, max );
}

internal static class Geometry
{
    /// <summary>The box around the points, none when there are none; one pass over them, without an enumerator or a box for each point.</summary>
    public static Rect2 Bounds( ReadOnlySpan<Point2> points )
    {
        if ( points.IsEmpty )
        {
            return default;
        }

        var left = points[0].X;
        var top = points[0].Y;
        var right = left;
        var bottom = top;
        for ( var index = 1; index < points.Length; index++ )
        {
            left = MathF.Min( left, points[index].X );
            top = MathF.Min( top, points[index].Y );
            right = MathF.Max( right, points[index].X );
            bottom = MathF.Max( bottom, points[index].Y );
        }

        return new( left, top, right, bottom );
    }

    public static float SegmentDistance( Point2 point, Point2 start, Point2 end )
    {
        double dx = end.X - ( double ) start.X, dy = end.Y - ( double ) start.Y;
        var length = dx * dx + dy * dy;
        var t = length == 0 ? 0 : Math.Clamp( ((point.X - start.X) * dx + (point.Y - start.Y) * dy) / length, 0, 1 );
        var x = point.X - (start.X + t * dx);
        var y = point.Y - (start.Y + t * dy);

        return ( float ) Math.Sqrt( x * x + y * y );
    }

    public static bool PolylineHit( ImmutableArray<Point2> points, Point2 point, float tolerance )
    {
        if ( points.IsDefaultOrEmpty )
        {
            return false;
        }

        if ( points.Length == 1 )
        {
            return SegmentDistance( point, points[0], points[0] ) <= tolerance;
        }

        // SegmentDistance rounds to float. Widen once so a rounded boundary hit survives the broad phase.
        var reach = ( double ) MathF.BitIncrement( tolerance );
        for ( var i = 1; i < points.Length; i++ )
        {
            if ( IsNearSegment( point, points[i - 1], points[i], reach ) &&
                 SegmentDistance( point, points[i - 1], points[i] ) <= tolerance )
            {
                return true;
            }
        }

        return false;
    }

    public static bool IsNearSegment( Point2 point, Point2 start, Point2 end, double reach )
    {
        return point.X >= Math.Min( start.X, end.X ) - reach && point.X <= Math.Max( start.X, end.X ) + reach &&
               point.Y >= Math.Min( start.Y, end.Y ) - reach && point.Y <= Math.Max( start.Y, end.Y ) + reach;
    }

    public static bool EllipseHit( Rect2 bounds, Point2 point, float tolerance )
    {
        var rx = bounds.Width / 2 + tolerance;
        var ry = bounds.Height / 2 + tolerance;
        if ( rx <= 0 || ry <= 0 )
        {
            return SegmentDistance( point, bounds.Center, bounds.Center ) <= tolerance;
        }

        var dx = (point.X - bounds.Center.X) / rx;
        var dy = (point.Y - bounds.Center.Y) / ry;

        return dx * dx + dy * dy <= 1;
    }
}
