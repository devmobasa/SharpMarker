using System.Globalization;

namespace SharpMarker.Configurator;

/// <summary>
/// The companion runs under Xwayland. When the compositor renders X11 clients at physical pixels (for example
/// Hyprland's <c>xwayland:force_zero_scaling</c>), desktops tell X11 toolkits their scale through <c>GDK_SCALE</c>.
/// Avalonia's X11 backend reads its own and Qt's scale variables and <c>Xft.dpi</c>, but not <c>GDK_SCALE</c>, so a
/// window would otherwise open at 1× on a high-density output. An explicit Avalonia or Qt setting always wins.
/// </summary>
internal static class CompanionScaling
{
    internal const string AvaloniaGlobal = "AVALONIA_GLOBAL_SCALE_FACTOR";

    private static readonly string[] ExplicitSettings =
        [AvaloniaGlobal, LocalNames.AVALONIASCREENSCALEFACTORS, LocalNames.QTSCALEFACTOR, LocalNames.QTSCREENSCALEFACTORS];

    /// <summary>Returns the scale applied from <c>GDK_SCALE</c>, or null when nothing was changed.</summary>
    internal static double? Apply( Func<string, string?> read, Action<string, string> write )
    {
        if ( ExplicitSettings.Any( name => !string.IsNullOrWhiteSpace( read( name ) ) ) )
        {
            return null;
        }

        var text = read( LocalNames.GDKSCALE );
        if ( !double.TryParse( text, NumberStyles.Float, CultureInfo.InvariantCulture, out var scale ) || !double.IsFinite( scale ) || scale <= 1 || scale > 4 )
        {
            return null;
        }

        write( AvaloniaGlobal, scale.ToString( LocalNames.RoundTrip, CultureInfo.InvariantCulture ) );

        return scale;
    }
}

file static class LocalNames
{
    internal const string AVALONIASCREENSCALEFACTORS = "AVALONIA_SCREEN_SCALE_FACTORS";

    internal const string GDKSCALE = "GDK_SCALE";

    internal const string QTSCALEFACTOR = "QT_SCALE_FACTOR";

    internal const string QTSCREENSCALEFACTORS = "QT_SCREEN_SCALE_FACTORS";

    internal const string RoundTrip = "R";
}
