using System.Globalization;

namespace SharpMarker.Interaction.Localization;

public abstract partial class ToolbarStylesText
{
    /// <summary>The colour button's tooltip while its colour is hard to see on the page's board, naming the board.</summary>
    public abstract string ColorHardToSeeOn( string board );
}

public sealed partial class EnglishToolbarStylesText : ToolbarStylesText
{
    private readonly string _colorHardToSeeOn;

    public override string ColorHardToSeeOn( string board ) => string.Format( CultureInfo.InvariantCulture, _colorHardToSeeOn, board );
}

public sealed partial class SimplifiedChineseToolbarStylesText : ToolbarStylesText
{
    private readonly string _colorHardToSeeOn;

    public override string ColorHardToSeeOn( string board ) => string.Format( CultureInfo.InvariantCulture, _colorHardToSeeOn, board );
}
