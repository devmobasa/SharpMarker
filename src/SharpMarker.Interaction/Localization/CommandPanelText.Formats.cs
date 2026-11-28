namespace SharpMarker.Interaction.Localization;

public abstract partial class CommandPanelText
{
    public abstract string Filter( string query );

    public abstract string EscapeCloseScroll( string value );
}

public sealed partial class EnglishCommandPanelText
{
    private readonly string _filter;

    private readonly string _escapeCloseScroll;

    public override string Filter( string query ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _filter, query );

    public override string EscapeCloseScroll( string value ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _escapeCloseScroll, value );
}
