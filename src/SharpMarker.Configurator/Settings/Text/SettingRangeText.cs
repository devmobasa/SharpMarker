using System.Globalization;
using SharpMarker.Config;

namespace SharpMarker.Configurator;

/// <summary>
/// The ranges the setting descriptions name, written from the limits the configuration keeps the settings to, which the Settings number
/// boxes offer too; a description can no longer name another range. Both languages write a range as its bounds joined by an en dash.
/// </summary>
internal static class SettingRangeText
{
    internal static readonly string Magnification = Of( SpotlightValues.MinimumMagnification, SpotlightValues.MaximumMagnification );

    internal static readonly string DimOpacity = Of( SpotlightValues.MinimumDimOpacity, SpotlightValues.MaximumDimOpacity );

    internal static readonly string Feather = Of( SpotlightValues.MinimumFeather, SpotlightValues.MaximumFeather );

    internal static readonly string HudChips = Of( InputHudLimits.MinimumMaxEntries, InputHudLimits.MaximumMaxEntries );

    internal static readonly string TimerMinutes = Of( PresenterTimerLimits.MinimumMinutes, PresenterTimerLimits.MaximumMinutes );

    internal static readonly string HighlighterOpacity =
        Of( DrawingDefaultLimits.MinimumHighlighterOpacity, DrawingDefaultLimits.MaximumHighlighterOpacity );

    internal static readonly string PolygonSides = Of( DrawingDefaultLimits.MinimumPolygonSides, DrawingDefaultLimits.MaximumPolygonSides );

    internal static readonly string FontWeight = Of( DrawingDefaultLimits.MinimumFontWeight, DrawingDefaultLimits.MaximumFontWeight );

    internal static readonly string UndoSteps = Of( DrawingDefaultLimits.MinimumUndoLimit, DrawingDefaultLimits.MaximumUndoLimit );

    internal static readonly string StepSteps = Of( DrawingDefaultLimits.MinimumCustomSteps, DrawingDefaultLimits.MaximumCustomSteps );

    internal static readonly string PageSize = Of( PdfPageLimits.MinimumCustomSize, PdfPageLimits.MaximumCustomSize );

    internal static readonly string Margin = Of( 0, PdfPageLimits.MaximumMargin );

    internal static readonly string ImportDpi = Of( PdfImportLimits.MinimumDpi, PdfImportLimits.MaximumDpi );

    internal static readonly string ContentPadding = Of( 0, PdfPageLimits.MaximumContentPadding );

    internal static readonly string LabelFontSize = Of( PdfPageLimits.MinimumLabelFontSize, PdfPageLimits.MaximumLabelFontSize );

    internal static readonly string UpdateCheckHours = Of( DaemonLimits.MinimumUpdateCheckHours, DaemonLimits.MaximumUpdateCheckHours );

    internal static readonly string BufferCount = Of( PerformanceLimits.MinimumBufferCount, PerformanceLimits.MaximumBufferCount );

    internal static readonly string BoardCount = Of( BoardsConfig.SmallestMaxCount, BoardsConfig.LargestMaxCount );

    internal static readonly string BoardPeekDelay = Of( 0, BoardsConfig.LargestPeekDelayMs );

    /// <summary>The range a number box offers.</summary>
    internal static string Of( decimal minimum, decimal maximum ) => $"{Of( minimum )}–{Of( maximum )}";

    internal static string Of( decimal bound ) => bound.ToString( "0.####", CultureInfo.InvariantCulture );

    private static string Of( float minimum, float maximum ) => string.Create( CultureInfo.InvariantCulture, $"{minimum}–{maximum}" );

    private static string Of( int minimum, int maximum ) => string.Create( CultureInfo.InvariantCulture, $"{minimum}–{maximum}" );
}
