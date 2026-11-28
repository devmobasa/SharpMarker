using System.Globalization;

namespace SharpMarker.Configurator;

/// <summary>Automatic names become stored user data and keep their invariant spelling in every interface language.</summary>
internal static class SavedNames
{
    private const string BoardPrefix = "Board ";

    private const string ProfilePrefix = "Profile ";

    internal static string Board( int number ) => BoardPrefix + number.ToString( CultureInfo.InvariantCulture );

    internal static string Profile( int number ) => ProfilePrefix + number.ToString( CultureInfo.InvariantCulture );
}
