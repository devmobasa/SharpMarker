namespace SharpMarker.Interaction.Localization;

public sealed partial class SimplifiedChineseSceneNoticesText
{
    private readonly string _unpin;

    private readonly string _pin;

    public override string PinnedBoard( string name, bool pinned ) => string.Format( System.Globalization.CultureInfo.InvariantCulture,
         pinned ? _unpin : _pin, name );
}
