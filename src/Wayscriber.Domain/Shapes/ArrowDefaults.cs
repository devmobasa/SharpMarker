namespace Wayscriber.Domain;

public sealed record ArrowDefaults(
    ArrowStyle Style = ArrowStyle.Standard,
    ArrowHeads Heads = ArrowHeads.End,
    bool Numbered = false,
    float Bend = 0.25f,
    float HeadLength = 32,
    float HeadAngle = 28 )
{
    public const float DefaultLabelSize = 16;

    public const float MinimumLabelSize = 10;

    public const float MaximumLabelSize = 28;

    public bool IsValid( ) => Enum.IsDefined( Style ) &&
                              Enum.IsDefined( Heads ) &&
                              float.IsFinite( Bend ) &&
                              Bend is >= -1 and <= 1 &&
                              float.IsFinite( HeadLength ) &&
                              HeadLength is >= 1 and <= 500 &&
                              float.IsFinite( HeadAngle ) &&
                              HeadAngle is >= 5 and <= 85;

    public ArrowDefaults? WithProperty( string id, PropertyValue value )
    {
        var changed = (id, value) switch
        {
            (DrawingPropertyNames.ArrowStyle, PropertyValue.Choice choice ) when DrawingChoices.ArrowStyleFromValue( choice.Value ) is { } style => this with
            {
                Style = style
            },
            (DrawingPropertyNames.Heads, PropertyValue.Choice choice ) when DrawingChoices.HeadsFromValue( choice.Value ) is { } heads => this with
            {
                Heads = heads
            },
            (DrawingPropertyNames.Bend, PropertyValue.Number number ) => this with { Bend = number.Value },
            (DrawingPropertyNames.HeadLength, PropertyValue.Number number ) => this with { HeadLength = number.Value },
            (DrawingPropertyNames.HeadAngle, PropertyValue.Number number ) => this with { HeadAngle = number.Value },
            _ => null
        };

        return changed?.IsValid( ) == true ? changed : null;
    }
}
