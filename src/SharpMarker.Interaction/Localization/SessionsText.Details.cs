namespace SharpMarker.Interaction.Localization;

public abstract partial class SessionsText
{
    public abstract string Recent( string name, bool forget );

    public abstract string Title( string name );

    public abstract string NoRecent { get; }

    public abstract string EscapeClose { get; }

    public abstract string Summary( int scenes, DateTimeOffset? savedAtUtc, long? assetBytes );
}

public sealed partial class EnglishSessionsText
{
    private readonly string _forget;

    private readonly string _recent;

    public override string Recent( string name, bool forget ) => string.Format( System.Globalization.CultureInfo.InvariantCulture,
         forget ? _forget : _recent, name );

    private readonly string _title;

    public override string Title( string name ) => string.Format( System.Globalization.CultureInfo.InvariantCulture, _title, name );

    public override string NoRecent { get; }

    public override string EscapeClose { get; }

    private readonly string _unsaved;

    private readonly string _saved;

    private readonly string _page;

    private readonly string _pages;

    private readonly string _kib;

    private readonly string _mb;

    public override string Summary( int scenes, DateTimeOffset? savedAtUtc, long? assetBytes )
    {
        var culture = System.Globalization.CultureInfo.InvariantCulture;
        var saved = _unsaved;
        if ( savedAtUtc is { } time )
        {
            var date = time.ToLocalTime( ).ToString( "d MMM, HH:mm", culture );
            saved = string.Format( culture, _saved, date );
        }

        var images = ImageBytes( assetBytes );

        return string.Format( culture, scenes == 1 ? _page : _pages, scenes, saved, images );
    }

    private string ImageBytes( long? bytes )
    {
        if ( bytes is null or 0 )
        {
            return "";
        }

        if ( bytes < Units.BytesPerMiB )
        {
            return string.Format( System.Globalization.CultureInfo.InvariantCulture, _kib, bytes.Value / Units.BytesPerKiB );
        }

        return string.Format( System.Globalization.CultureInfo.InvariantCulture, _mb, bytes.Value / ( double ) Units.BytesPerMiB );
    }

    private static class Units
    {
        internal const int BytesPerKiB = 1024;

        internal const int BytesPerMiB = BytesPerKiB * BytesPerKiB;
    }
}
