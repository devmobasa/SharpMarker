using System.Collections.Immutable;

namespace Wayscriber.Domain.Kinds;

public sealed class ArrowKind( ) : ShapeKind<ArrowShape>( DrawingKindNames.Arrow,
    ShapeCapabilities.Resize | ShapeCapabilities.Rotate | ShapeCapabilities.Recolor | ShapeCapabilities.Arrowheads )
{
    public override IReadOnlyList<HandleSpec> Handles( Shape shape, ShapeContext context )
    {
        var path = ( ArrowShape ) shape;

        return path is { ArrowStyle: ArrowStyle.Curved, Locked: false }
            ?
            [
                new( new( DrawingHandleNames.Start ), path.Start ), new( new( DrawingHandleNames.End ), path.End ),
                new( new( DrawingHandleNames.Bend ), ArrowCurveGeometry.Point( path, 0.5f ) )
            ]
            : [new( new( DrawingHandleNames.Start ), path.Start ), new( new( DrawingHandleNames.End ), path.End )];
    }

    public override Shape MoveHandle( Shape shape, HandleId handle, Point2 point, HandleOptions options, ShapeContext context )
    {
        if ( !Coordinate.Editable( point ) )
        {
            return shape;
        }

        var path = ( ArrowShape ) shape;
        if ( handle.Value == DrawingHandleNames.Bend )
        {
            return MoveBend( path, point, options, context );
        }

        if ( handle.Value is not (DrawingHandleNames.Start or DrawingHandleNames.End) )
        {
            throw new ArgumentException( "Unknown endpoint", nameof( handle ) );
        }

        var fixedPoint = handle.Value == DrawingHandleNames.Start ? path.End : path.Start;
        var oldPoint = handle.Value == DrawingHandleNames.Start ? path.Start : path.End;
        if ( options.Snap )
        {
            var slope = oldPoint - fixedPoint;
            var length = slope.Length;
            if ( length > 0 )
            {
                var delta = point - fixedPoint;
                var scale = (delta.X * slope.X + delta.Y * slope.Y) / (length * length);
                point = fixedPoint + slope * scale;
            }
        }

        var changed = handle.Value == DrawingHandleNames.Start ? path with { Start = point } : path with { End = point };

        return ShapeTransforms.ApplyLocalChange( path, changed, Bounds( path, context ), Bounds( changed, context ), fixedPoint, fixedPoint );
    }

    private Shape MoveBend( ArrowShape path, Point2 point, HandleOptions options, ShapeContext context )
    {
        if ( path is { Locked: true } or { ArrowStyle: not ArrowStyle.Curved } )
        {
            return path;
        }

        var bend = Math.Clamp( 2 * ArrowCurveGeometry.BendThrough( path.Start, path.End, point ), -1, 1 );
        if ( options.Snap )
        {
            bend = MathF.Round( bend * 10, MidpointRounding.AwayFromZero ) / 10;
        }

        var changed = path with { Bend = bend };

        return ShapeTransforms.ApplyLocalChange( path, changed, Bounds( path, context ), Bounds( changed, context ), path.Start, changed.Start );
    }

    protected override bool WithinEditingRange( ArrowShape shape ) =>
        Coordinate.Editable( shape.Start ) && Coordinate.Editable( shape.End ) && Coordinate.Editable( shape.Bend );

    protected override ArrowShape PasteCounters( ArrowShape shape, ref ShapeCounters counters )
    {
        if ( shape.Label is null )
        {
            return shape;
        }

        var label = counters.NextArrowLabel;
        counters = counters with { NextArrowLabel = checked(label + 1) };

        return shape with { Label = label };
    }

    protected override ShapeInspection Inspection( ArrowShape shape ) => new( base.Inspection( shape )
                                                                                  .Valid &&
                                                                              Enum.IsDefined( shape.ArrowStyle ) &&
                                                                              Enum.IsDefined( shape.Heads ) &&
                                                                              float.IsFinite( shape.Bend ) &&
                                                                              shape.Bend is >= -1 and <= 1 &&
                                                                              shape.Label is null or > 0 &&
                                                                              float.IsFinite( shape.LabelSize ) &&
                                                                              shape.LabelSize is >= ArrowDefaults.MinimumLabelSize
                                                                                  and <= ArrowDefaults.MaximumLabelSize, [], ArrowLabel: shape.Label );

    protected override Rect2 Bounds( ArrowShape shape, ShapeContext context )
    {
        var bounds = ArrowCurveGeometry.Bounds( shape );
        foreach ( var head in ( ReadOnlySpan<ArrowHead?> ) [ArrowHeadGeometry.EndHead( shape ), ArrowHeadGeometry.StartHead( shape )] )
        {
            if ( head is { } visible )
            {
                bounds = bounds.Union( Geometry.Bounds( [visible.Left, visible.Tip, visible.Right, visible.Inner, visible.LeftWing, visible.RightWing] ) );
            }
        }

        return shape.Label is null ? bounds : bounds.Union( LabelBox( shape, context ) );
    }

    internal static Rect2 LabelBox( ArrowShape shape, ShapeContext context ) => ArrowCurveGeometry.LabelBox( shape,
        context.TextLayout.Layout( shape.Label!.Value.ToString( System.Globalization.CultureInfo.InvariantCulture ), ArrowCurveGeometry.LabelStyle( shape ),
                null )
            .Size );

    protected override bool Hit( ArrowShape shape, Point2 point, float tolerance, ShapeContext context )
    {
        if ( shape.Label is not null &&
             LabelBox( shape, context )
                 .Inflate( tolerance )
                 .Contains( point ) )
        {
            return true;
        }

        if ( ArrowHeadGeometry.HitsShaft( shape, ArrowHeadGeometry.Shaft( shape ), point, tolerance ) )
        {
            return true;
        }

        return ArrowHeadGeometry.EndHead( shape ) is { } end && ArrowHeadGeometry.HitsHead( end, point, tolerance, shape.Style.Width ) ||
               ArrowHeadGeometry.StartHead( shape ) is { } start && ArrowHeadGeometry.HitsHead( start, point, tolerance, shape.Style.Width );
    }

    /// <summary>Start, End, then the outer triangle (base corner, tip, base corner) of the end head and of the start head.</summary>
    public static ImmutableArray<Point2> Vertices( ArrowShape shape )
    {
        var result = ImmutableArray.CreateBuilder<Point2>( );
        result.Add( shape.Start );
        result.Add( shape.End );
        foreach ( var head in ( ReadOnlySpan<ArrowHead?> ) [ArrowHeadGeometry.EndHead( shape ), ArrowHeadGeometry.StartHead( shape )] )
        {
            if ( head is { } visible )
            {
                result.Add( visible.Left );
                result.Add( visible.Tip );
                result.Add( visible.Right );
            }
        }

        return result.ToImmutable( );
    }

    protected override ArrowShape ResizeGeometry( ArrowShape shape, Rect2 from, Rect2 to )
    {
        var start = Map( shape.Start, from, to );
        var end = Map( shape.End, from, to );
        var control = Map( ArrowCurveGeometry.Control( shape ), from, to );

        return shape with { Start = start, End = end, Bend = ArrowCurveGeometry.BendThrough( start, end, control ) };
    }

    protected override Point2 FixedPoint( ArrowShape shape, ShapeContext context ) => shape.Start;

    protected override IEnumerable<PropertySpec> SpecificProperties( ArrowShape shape )
    {
        yield return new( new( DrawingPropertyNames.ArrowStyle ), DomainText.Captions.Style,
             new PropertyValue.Choice( DrawingChoices.ArrowStyleValue( shape.ArrowStyle ) ),
            Choices: DrawingChoices.ArrowStyles );

        yield return new( new( DrawingPropertyNames.Heads ), DomainText.Captions.Heads, new PropertyValue.Choice( DrawingChoices.HeadsValue( shape.Heads ) ),
            Choices: DrawingChoices.Heads );
        if ( shape.ArrowStyle == ArrowStyle.Curved )
        {
            yield return Number( DrawingPropertyNames.Bend, DomainText.Captions.Bend, shape.Bend, -1, 1 );
        }

        yield return Number( DrawingPropertyNames.HeadLength, DomainText.Captions.HeadLength, shape.HeadLength, 1, 500 );
        yield return Number( DrawingPropertyNames.HeadAngle, DomainText.Captions.HeadAngle, shape.HeadAngle, 5, 85 );
        yield return Number( DrawingPropertyNames.Label, DomainText.Captions.Label, shape.Label ?? 0, 0, int.MaxValue );
    }

    protected override ArrowShape SetSpecific( ArrowShape shape, string id, PropertyValue value ) => id switch
    {
        DrawingPropertyNames.ArrowStyle => shape with { ArrowStyle = DrawingChoices.ArrowStyleFromValue( (( PropertyValue.Choice ) value).Value )!.Value },
        DrawingPropertyNames.Heads => shape with { Heads = DrawingChoices.HeadsFromValue( (( PropertyValue.Choice ) value).Value )!.Value },
        DrawingPropertyNames.Bend => shape with { Bend = (( PropertyValue.Number ) value).Value },
        DrawingPropertyNames.HeadLength => shape with { HeadLength = (( PropertyValue.Number ) value).Value },
        DrawingPropertyNames.HeadAngle => shape with { HeadAngle = (( PropertyValue.Number ) value).Value },
        DrawingPropertyNames.Label => shape with
        {
            Label = (( PropertyValue.Number ) value).Value <= 0 ? null : ( int ) (( PropertyValue.Number ) value).Value
        },
        _ => base.SetSpecific( shape, id, value )
    };
}
