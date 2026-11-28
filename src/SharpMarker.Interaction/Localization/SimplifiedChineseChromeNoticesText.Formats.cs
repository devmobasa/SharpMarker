namespace SharpMarker.Interaction.Localization;

public sealed partial class SimplifiedChineseChromeNoticesText
{
    private readonly string _on;

    private readonly string _inputHudPlace;

    private readonly string _toLeave;

    private readonly string _spotlight;

    private readonly string _highlightRingSize;

    private readonly string _saving;

    public override string On( string name ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _on, name );

    public override string ToLeave( string name, string key ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _toLeave, name, key );

    public override string Spotlight( float spotlightMagnification ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _spotlight, spotlightMagnification );

    public override string HighlightRingSize( float radius ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _highlightRingSize, radius );

    public override string Saving( string name, string currentDirectory ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _saving, name, currentDirectory );

    public override string InputHudPlace( string place ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _inputHudPlace, place );
}
