using System.Collections.Frozen;
using System.Collections.Immutable;
using SharpMarker.Domain.Kinds;

namespace SharpMarker.Domain;

/// <summary>
/// The property, shape, polygon and choice tables, keyed by stable identities and built once from the language's own captions on first
/// use, so a language supplies only the captions.
/// </summary>
public abstract partial class CaptionsText
{
    public IReadOnlyDictionary<string, string> PropertyLabels => field ??= BuildPropertyLabels( );

    public IReadOnlyDictionary<string, string> ShapeNames => field ??= BuildShapeNames( );

    public IReadOnlyDictionary<PolygonGeneratorKind, string> PolygonNames => field ??= BuildPolygonNames( );

    public IReadOnlyDictionary<(string Property, string Value), PropertyChoice> Choices => field ??= BuildChoices( );

    public PropertySpec Property( PropertySpec property )
    {
        var label = PropertyLabels.GetValueOrDefault( property.Id.Value, property.Label );
        if ( property.Choices.IsDefault )
        {
            return property with { Label = label };
        }

        var choices = property.Choices.Select( choice => Choices.GetValueOrDefault( (property.Id.Value, choice.Value), choice ) ).ToImmutableArray( );

        return property with { Label = label, Choices = choices };
    }

    private FrozenDictionary<string, string> BuildPropertyLabels( ) => new Dictionary<string, string>( StringComparer.Ordinal )
    {
        [DrawingPropertyNames.Stroke] = Color,
        [DrawingPropertyNames.Width] = Width,
        [DrawingPropertyNames.Fill] = Fill,
        [DrawingPropertyNames.Opacity] = Opacity,
        [DrawingPropertyNames.Rotation] = Rotation,
        [DrawingPropertyNames.Radius] = Radius,
        [DrawingPropertyNames.Text] = Text,
        [DrawingPropertyNames.FontSize] = FontSize,
        [DrawingPropertyNames.FontWeight] = Weight,
        [DrawingPropertyNames.FontItalic] = Italic,
        [DrawingPropertyNames.TextHalo] = TextHalo,
        [DrawingPropertyNames.FontFamily] = FontFamily,
        [DrawingPropertyNames.Background] = Background,
        [DrawingPropertyNames.Strength] = Strength,
        [DrawingPropertyNames.RedactionMode] = Mode,
        [DrawingPropertyNames.RedactionArea] = Area,
        [DrawingPropertyNames.ArrowStyle] = Style,
        [DrawingPropertyNames.Heads] = Heads,
        [DrawingPropertyNames.Bend] = Bend,
        [DrawingPropertyNames.HeadLength] = HeadLength,
        [DrawingPropertyNames.HeadAngle] = HeadAngle,
        [DrawingPropertyNames.Label] = Label,
        [DrawingPropertyNames.Sides] = Sides
    }.ToFrozenDictionary( StringComparer.Ordinal );

    private FrozenDictionary<string, string> BuildShapeNames( ) => new Dictionary<string, string>( StringComparer.Ordinal )
    {
        [DrawingKindNames.Stroke] = Stroke,
        [DrawingKindNames.Line] = Line,
        [DrawingKindNames.Arrow] = Arrow,
        [DrawingKindNames.Rectangle] = Rectangle,
        [DrawingKindNames.Ellipse] = Ellipse,
        [DrawingKindNames.Polygon] = Polygon,
        [DrawingKindNames.Callout] = Callout,
        [DrawingKindNames.Image] = Image,
        [DrawingKindNames.Text] = Text,
        [DrawingKindNames.Redaction] = Redaction
    }.ToFrozenDictionary( StringComparer.Ordinal );

    private FrozenDictionary<PolygonGeneratorKind, string> BuildPolygonNames( ) => new Dictionary<PolygonGeneratorKind, string>
    {
        [PolygonGeneratorKind.Triangle] = Triangle,
        [PolygonGeneratorKind.Parallelogram] = Parallelogram,
        [PolygonGeneratorKind.Rhombus] = Rhombus,
        [PolygonGeneratorKind.Freeform] = FreeformPolygon,
        [PolygonGeneratorKind.Regular] = Polygon
    }.ToFrozenDictionary( );

    private FrozenDictionary<(string Property, string Value), PropertyChoice> BuildChoices( ) =>
        new Dictionary<(string Property, string Value), PropertyChoice>
        {
            [(DrawingPropertyNames.ArrowStyle, DrawingChoices.Values.Standard)] = new( DrawingChoices.Values.Standard, Standard ),
            [(DrawingPropertyNames.ArrowStyle, DrawingChoices.Values.Pointy)] = new( DrawingChoices.Values.Pointy, Pointy ),
            [(DrawingPropertyNames.ArrowStyle, DrawingChoices.Values.Curved)] = new( DrawingChoices.Values.Curved, Curved ),
            [(DrawingPropertyNames.Heads, DrawingChoices.Values.End)] = new( DrawingChoices.Values.End, End ),
            [(DrawingPropertyNames.Heads, DrawingChoices.Values.Start)] = new( DrawingChoices.Values.Start, Start ),
            [(DrawingPropertyNames.Heads, DrawingChoices.Values.Both)] = new( DrawingChoices.Values.Both, Both ),
            [(DrawingPropertyNames.RedactionMode, DrawingChoices.Values.Secure)] = new( DrawingChoices.Values.Secure, Secure ),
            [(DrawingPropertyNames.RedactionMode, DrawingChoices.Values.BlackOut)] = new( DrawingChoices.Values.BlackOut, BlackOut, ControlId: "Black out" ),
            [(DrawingPropertyNames.RedactionMode, DrawingChoices.Values.Blur)] = new( DrawingChoices.Values.Blur, BlurVisualOnly, Blur, "Blur · visual only" ),
            [(DrawingPropertyNames.RedactionMode, DrawingChoices.Values.Pixelate)] = new( DrawingChoices.Values.Pixelate, PixelateVisualOnly, Pixelate,
                "Pixelate · visual only" ),
            [(DrawingPropertyNames.RedactionArea, DrawingChoices.Values.Rectangle)] = new( DrawingChoices.Values.Rectangle, Rectangle ),
            [(DrawingPropertyNames.RedactionArea, DrawingChoices.Values.Ellipse)] = new( DrawingChoices.Values.Ellipse, Ellipse )
        }.ToFrozenDictionary( );
}
