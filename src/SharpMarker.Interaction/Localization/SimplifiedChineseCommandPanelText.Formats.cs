namespace SharpMarker.Interaction.Localization;

public sealed partial class SimplifiedChineseCommandPanelText
{
    private readonly string _filter;

    private readonly string _escapeCloseScroll;

    public override string Filter( string query ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _filter, query );

    public override string EscapeCloseScroll( string value ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _escapeCloseScroll, value );
}
