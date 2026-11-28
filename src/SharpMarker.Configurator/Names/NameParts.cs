using System.Globalization;

namespace SharpMarker.Configurator;

/// <summary>How the parts of a control's name are written, for every page: one separator, and ids and titles reduced to a name part.</summary>
internal static class NameParts
{
    /// <summary>What stands between the parts of a name.</summary>
    internal const char Separator = '_';

    private const char IdSeparator = '.';

    private const char IdDash = '-';

    /// <summary>An id or a JSON key as a part of a name: its dots and dashes written as separators.</summary>
    internal static string Underscored( string id ) => id
        .Replace( IdSeparator, Separator )
        .Replace( IdDash, Separator );

    /// <summary>A name followed by a number, the way a repeated control is named.</summary>
    internal static string Numbered( string name, int number ) => name + Separator + number.ToString( CultureInfo.InvariantCulture );
}
