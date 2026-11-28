namespace SharpMarker.Config;

public static class ZoomPillNames
{
    public const string Surface = "zoom-pill";

    public const string OnlyWhenZoomedKey = "zoomPillOnlyWhenZoomed";

    public const string ShowKey = "showZoomPill";

    public const string PositionKey = "zoomPillPosition";

    public const string FontSizeKey = "zoomPillFontSize";

    public const string PaddingKey = "zoomPillPadding";

    public const string BackgroundKey = "zoomPillBackground";

    public const string TextKey = "zoomPillText";

    public const string FontFamilyKey = "zoomPillFontFamily";

    public const float DefaultFontSize = 13;

    public const float DefaultPadding = 2;

    public const float MinimumFontSize = 8;

    public const float MaximumFontSize = 48;

    public const float MinimumPadding = 0;

    public const float MaximumPadding = 32;

    internal static float FontSize( float value ) => Math.Clamp( StatusBarNames.Finite( value, DefaultFontSize ), MinimumFontSize, MaximumFontSize );

    internal static float Padding( float value ) => Math.Clamp( StatusBarNames.Finite( value, DefaultPadding ), MinimumPadding, MaximumPadding );

    /// <summary>Malformed names fall back; unknown installed families remain portable authored choices.</summary>
    internal static string? Family( string? value )
    {
        var family = value?.Trim( );
        if ( string.IsNullOrEmpty( family ) || family.Any( char.IsControl ) )
        {
            return null;
        }

        return family;
    }
}
