namespace SharpMarker.Interaction.Localization;

public sealed class EnglishEyedropperText : EyedropperText
{
    public EnglishEyedropperText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        CloseTheColorPickerFirst = transform( "Close the colour picker first" );
        ClickAnywhereToPickItsColourEscCancels = transform( "Click anywhere to pick its colour · Esc cancels" );
    }

    public override string CloseTheColorPickerFirst { get; }

    public override string ClickAnywhereToPickItsColourEscCancels { get; }
}
