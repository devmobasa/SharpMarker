namespace SharpMarker.Interaction.Localization;

public abstract partial class ToolbarNoticesText
{
    public abstract string Palette( string name );

    public abstract string ItemHidden( string name );

    public abstract string SwatchIsNow( int number, string color );
}

public sealed partial class EnglishToolbarNoticesText
{
    private readonly string _palette;

    private readonly string _itemHidden;

    private readonly string _swatchIsNow;

    public override string Palette( string name ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _palette, name );

    public override string ItemHidden( string name ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _itemHidden, name );

    public override string SwatchIsNow( int number, string color ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _swatchIsNow, number, color );
}
