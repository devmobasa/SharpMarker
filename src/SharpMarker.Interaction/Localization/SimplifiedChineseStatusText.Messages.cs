using System.Globalization;

namespace SharpMarker.Interaction.Localization;

public sealed partial class SimplifiedChineseStatusText
{
    private readonly string _page;

    private readonly string _pixels;

    private readonly string _strength;

    private readonly string _magnification;

    private readonly string _freezeMagnification;

    private readonly string _selectionSize;

    private readonly string _selectionItems;

    public override string HelpTooltip { get; }

    public override string SearchEveryCommand { get; }

    public override string PagePosition( int position, int count ) => string.Format( CultureInfo.InvariantCulture, _page, position, count );

    public override string Pixels( float value ) => string.Format( CultureInfo.InvariantCulture, _pixels, value );

    public override string Strength( float value ) => string.Format( CultureInfo.InvariantCulture, _strength, value );

    public override string Magnification( float value, bool freeze ) =>
        string.Format( CultureInfo.InvariantCulture, freeze ? _freezeMagnification : _magnification, value );

    public override string Selection( int count, float width, float height )
    {
        var size = string.Format( CultureInfo.InvariantCulture, _selectionSize, width, height );

        return count == 1 ? size : string.Format( CultureInfo.InvariantCulture, _selectionItems, count, size );
    }
}
