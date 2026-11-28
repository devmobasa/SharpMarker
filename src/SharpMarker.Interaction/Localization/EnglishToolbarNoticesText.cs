namespace SharpMarker.Interaction.Localization;

public sealed partial class EnglishToolbarNoticesText : ToolbarNoticesText
{
    public EnglishToolbarNoticesText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        _palette = transform( "Palette: {0}" );
        _itemHidden = transform( "{0} hidden" );
        _swatchIsNow = transform( "Swatch {0} is now {1}" );
        SelectADrawingFirst = transform( "Select a drawing first" );
        StyleLibraryPersistenceIsNotAvailableYet = transform( "Style library persistence is not available yet." );
    }

    public override string SelectADrawingFirst { get; }

    public override string StyleLibraryPersistenceIsNotAvailableYet { get; }
}
