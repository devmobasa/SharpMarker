using System.Globalization;

namespace SharpMarker.Interaction.Localization;

public abstract partial class StatusText
{
    public abstract string HelpTooltip { get; }

    public abstract string SearchEveryCommand { get; }

    public abstract string PagePosition( int position, int count );

    public abstract string Pixels( float value );

    public abstract string Strength( float value );

    public abstract string Magnification( float value, bool freeze );

    public abstract string Selection( int count, float width, float height );
}

public sealed partial class EnglishStatusText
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
