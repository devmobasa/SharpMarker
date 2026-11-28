namespace SharpMarker.Interaction.Localization;

public abstract partial class PropertiesText
{
    public abstract string Objects( int count );

    public abstract string Kinds( int length );

    public abstract string Note( string name );

    public abstract string NextColorPalette( string name );
}

public sealed partial class EnglishPropertiesText
{
    private readonly string _objects;

    private readonly string _kinds;

    private readonly string _note;

    private readonly string _nextColorPalette;

    public override string Objects( int count ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _objects, count );

    public override string Kinds( int length ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _kinds, length );

    public override string Note( string name ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _note, name );

    public override string NextColorPalette( string name ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _nextColorPalette, name );
}
