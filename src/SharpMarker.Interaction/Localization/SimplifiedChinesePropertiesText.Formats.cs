namespace SharpMarker.Interaction.Localization;

public sealed partial class SimplifiedChinesePropertiesText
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
