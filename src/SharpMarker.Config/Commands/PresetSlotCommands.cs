using System.Globalization;

namespace SharpMarker.Config;

/// <summary>Wayscriber-compatible command names. The suffix is the visible slot number, starting at one.</summary>
public static class PresetSlotCommands
{
    public const int Count = 5;

    public const string ApplyPrefix = "apply_preset_";

    public const string SavePrefix = "save_preset_";

    public const string ClearPrefix = "clear_preset_";

    private const string IdPrefix = "style.";

    private const char FirstSlotDigit = '1';

    private const char LastSlotDigit = '5';

    /// <summary>Config accepts Wayscriber 0.9's names while the catalogue keeps this version's stable dot-separated ids.</summary>
    internal static string NormalizeId( string value ) => TryParse( value, out _ ) ? IdPrefix + value.Replace( '_', '-' ) : value;

    public static string Apply( int number ) => ApplyPrefix + number.ToString( CultureInfo.InvariantCulture );

    public static string Save( int number ) => SavePrefix + number.ToString( CultureInfo.InvariantCulture );

    public static string Clear( int number ) => ClearPrefix + number.ToString( CultureInfo.InvariantCulture );

    private static readonly string[] Prefixes = [ApplyPrefix, SavePrefix, ClearPrefix];

    /// <remarks>Every availability check asks, so it allocates nothing.</remarks>
    public static bool TryParse( string name, out int index )
    {
        index = -1;
        var prefix = Prefix( name );
        if ( prefix is null || name.Length != prefix.Length + 1 || name[^1] is < FirstSlotDigit or > LastSlotDigit )
        {
            return false;
        }

        index = name[^1] - FirstSlotDigit;

        return true;
    }

    private static string? Prefix( string name )
    {
        foreach ( var prefix in Prefixes )
        {
            if ( name.StartsWith( prefix, StringComparison.Ordinal ) )
            {
                return prefix;
            }
        }

        return null;
    }
}
