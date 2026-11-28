namespace SharpMarker.Interaction.Localization;

public abstract partial class PopupText
{
    public abstract string PresetTitle( int number );

    public abstract string PresetEmpty( int number );

    public abstract string PresetDescription( int number, string description );

    public abstract string PresetTool( string tool, string color, string size );

    public abstract string EmptyPresetHint( int number, string save );

    public abstract string PresetHint( string description, string apply, string save, string clear );
}

public sealed partial class EnglishPopupText
{
    private readonly string _presetTitle;

    public override string PresetTitle( int number ) => string.Format( System.Globalization.CultureInfo.InvariantCulture, _presetTitle, number );

    private readonly string _presetEmpty;

    public override string PresetEmpty( int number ) => string.Format( System.Globalization.CultureInfo.InvariantCulture, _presetEmpty, number );

    private readonly string _presetDescription;

    public override string PresetDescription( int number, string description ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _presetDescription, number, description );

    private readonly string _presetTool;

    public override string PresetTool( string tool, string color, string size ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _presetTool, tool, color, size );

    private readonly string _emptyPresetHint;

    public override string EmptyPresetHint( int number, string save ) => string.Format( System.Globalization.CultureInfo.InvariantCulture,
         _emptyPresetHint, number, save );

    private readonly string _presetHint;

    public override string PresetHint( string description, string apply, string save, string clear ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _presetHint, description, apply, save, clear );
}
