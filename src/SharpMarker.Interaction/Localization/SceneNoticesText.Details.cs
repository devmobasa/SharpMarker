namespace SharpMarker.Interaction.Localization;

public abstract partial class SceneNoticesText
{
    public abstract string PinnedBoard( string name, bool pinned );
}

public sealed partial class EnglishSceneNoticesText
{
    private readonly string _unpin;

    private readonly string _pin;

    public override string PinnedBoard( string name, bool pinned ) => string.Format( System.Globalization.CultureInfo.InvariantCulture,
         pinned ? _unpin : _pin, name );
}
