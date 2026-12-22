using System.Globalization;

namespace SharpMarker.Config;

public static class RenderProfileNames
{
    public const string Section = "renderProfiles";

    public const string ActiveKey = "active";

    public const string ProfilesKey = "profiles";

    public const string ExportProfileKey = "exportProfile";

    public const string MappingsKey = "mappings";

    public const string Normal = "normal";

    public const string Print = "print";

    public const string HighContrast = "high-contrast";

    public const int RgbDigits = 6;

    public static string? Normalize( string? id )
    {
        if ( string.IsNullOrWhiteSpace( id ) )
        {
            return null;
        }

        return id
            .Trim( )
            .ToLowerInvariant( );
    }

    public static bool IsBuiltIn( string? id ) => id is Normal or Print or HighContrast;

    public static string Id( ColorProfile profile ) => profile switch
    {
        ColorProfile.Print => Print,
        ColorProfile.HighContrast => HighContrast,
        _ => Normal
    };

    public static ColorProfile BuiltIn( string id ) => id switch
    {
        Print => ColorProfile.Print,
        HighContrast => ColorProfile.HighContrast,
        _ => ColorProfile.Normal
    };

    public static bool TryRgb( string value, out uint rgb )
    {
        var hex = value
            .AsSpan( )
            .Trim( );
        if ( hex.StartsWith( "#" ) )
        {
            hex = hex[1..];
        }
        else if ( hex.StartsWith( "0x", StringComparison.OrdinalIgnoreCase ) )
        {
            hex = hex[2..];
        }

        rgb = 0;

        return hex.Length == RgbDigits && uint.TryParse( hex, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out rgb );
    }
}
