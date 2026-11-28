namespace SharpMarker.Domain;

public sealed record RedactionDefaults( RedactionMode Mode = RedactionMode.Secure, RedactionAreaKind Area = RedactionAreaKind.Rectangle, float Strength = 12 )
{
    public bool IsValid( ) => Enum.IsDefined( Mode ) && Enum.IsDefined( Area ) && float.IsFinite( Strength ) && Strength is >= 1 and <= 50;

    public RedactionDefaults? WithProperty( string id, PropertyValue value )
    {
        var changed = (id, value) switch
        {
            (DrawingPropertyNames.RedactionMode, PropertyValue.Choice choice ) => this with
            {
                Mode = choice.Value switch
                {
                    DrawingChoices.Values.Secure => RedactionMode.Secure,
                    DrawingChoices.Values.BlackOut => RedactionMode.BlackOut,
                    DrawingChoices.Values.Blur => RedactionMode.Blur,
                    DrawingChoices.Values.Pixelate => RedactionMode.Pixelate,
                    _ => ( RedactionMode ) (-1)
                }
            },
            (DrawingPropertyNames.RedactionArea, PropertyValue.Choice choice ) => this with
            {
                Area = choice.Value switch
                {
                    DrawingChoices.Values.Rectangle => RedactionAreaKind.Rectangle,
                    DrawingChoices.Values.Ellipse => RedactionAreaKind.Ellipse,
                    _ => ( RedactionAreaKind ) (-1)
                }
            },
            (DrawingPropertyNames.Strength, PropertyValue.Number number ) => this with { Strength = number.Value },
            _ => null
        };

        return changed?.IsValid( ) == true ? changed : null;
    }
}
