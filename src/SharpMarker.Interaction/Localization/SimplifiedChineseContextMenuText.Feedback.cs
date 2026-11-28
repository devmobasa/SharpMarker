namespace SharpMarker.Interaction.Localization;

public sealed partial class SimplifiedChineseContextMenuText
{
    public override string Footer { get; }

    private readonly string _selected;

    public override string Selected( int count ) => string.Format( System.Globalization.CultureInfo.InvariantCulture, _selected, count );
}
