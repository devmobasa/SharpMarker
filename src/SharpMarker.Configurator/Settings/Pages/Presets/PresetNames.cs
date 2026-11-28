using System.Globalization;

namespace SharpMarker.Configurator;

/// <summary>Invariant numbering and scale used by preset controls and their stable identities.</summary>
internal static class PresetNames
{
    internal const double PercentScale = 100;

    internal static string Number( int index ) => (index + 1).ToString( CultureInfo.InvariantCulture );
}
