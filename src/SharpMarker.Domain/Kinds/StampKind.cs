namespace SharpMarker.Domain.Kinds;

public sealed class StampKind( ) : ShapeKind<StampShape>( DrawingKindNames.Stamp,
    ShapeCapabilities.Resize | ShapeCapabilities.Rotate | ShapeCapabilities.Recolor | ShapeCapabilities.KeepAspect )
{
    protected override bool WithinEditingRange( StampShape shape ) => Coordinate.Editable( shape.Size );

    protected override ShapeInspection Inspection( StampShape shape ) => new(
        float.IsFinite( shape.Size ) && shape.Size is >= StampLimits.MinimumSize and <= StampLimits.MaximumSize && Enum.IsDefined( shape.Glyph ), [] );

    protected override Rect2 Bounds( StampShape shape, ShapeContext context ) => new( -shape.Size / 2, -shape.Size / 2, shape.Size / 2, shape.Size / 2 );

    protected override bool Hit( StampShape shape, Point2 point, float tolerance, ShapeContext context ) =>
        Bounds( shape, context ).Inflate( tolerance + shape.Style.Width / 2 ).Contains( point );

    protected override StampShape ResizeGeometry( StampShape shape, Rect2 from, Rect2 to ) => shape with
    {
        Size = Math.Clamp( MathF.Max( to.Width, to.Height ), StampLimits.MinimumSize, StampLimits.MaximumSize )
    };

    protected override IEnumerable<PropertySpec> SpecificProperties( StampShape shape ) =>
    [
        new( new( DrawingPropertyNames.StampGlyph ), DomainText.Captions.Glyph, new PropertyValue.Choice( StampChoices.Value( shape.Glyph ) ),
            Choices: StampChoices.All ),
        Number( DrawingPropertyNames.StampSize, DomainText.Captions.Size, shape.Size, StampLimits.MinimumSize, StampLimits.MaximumSize )
    ];

    protected override StampShape SetSpecific( StampShape shape, string id, PropertyValue value ) => id switch
    {
        DrawingPropertyNames.StampGlyph when value is PropertyValue.Choice choice && StampChoices.Parse( choice.Value ) is { } glyph =>
            shape with { Glyph = glyph },
        DrawingPropertyNames.StampSize when value is PropertyValue.Number number => shape with { Size = number.Value },
        _ => base.SetSpecific( shape, id, value )
    };
}
