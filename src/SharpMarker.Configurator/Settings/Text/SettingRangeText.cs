using System.Globalization;
using SharpMarker.Config;

namespace SharpMarker.Configurator;

/// <summary>
/// The ranges the setting descriptions name, which are the ranges the configuration keeps the settings to and the Settings number boxes
/// offer; a description can no longer name another range. Both languages write a range as its bounds joined by an en dash.
/// </summary>
internal static class SettingRangeText
{
    /// <summary>The range of the setting at a path such as drawing.fontWeight. A path without two bounds is a mistake in the texts.</summary>
    internal static string Of( string path )
    {
        var dot = path.IndexOf( '.' );
        if ( SettingRange.Of( path[..dot], path[(dot + 1)..] ) is not { Minimum: { } minimum, Maximum: { } maximum } )
        {
            throw new ArgumentOutOfRangeException( nameof( path ), path, null );
        }

        return Of( minimum, maximum );
    }

    /// <summary>The range a number box offers.</summary>
    internal static string Of( decimal minimum, decimal maximum ) => $"{Of( minimum )}–{Of( maximum )}";

    internal static string Of( decimal bound ) => bound.ToString( "0.####", CultureInfo.InvariantCulture );
}
