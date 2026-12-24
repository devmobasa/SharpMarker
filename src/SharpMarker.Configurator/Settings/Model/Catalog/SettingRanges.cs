using SharpMarker.Config;

namespace SharpMarker.Configurator.Model;

/// <summary>
/// The range each numeric setting's box offers: the bounds a load keeps the setting to, which Config gives, and the step of one click,
/// which is 1 for a setting without an entry here.
/// </summary>
internal static class SettingRanges
{
    private static readonly Dictionary<string, decimal> Steps = new( StringComparer.Ordinal )
    {
        [SettingsCatalogNames.BoardsPeekDelayMs] = 10,
        [SettingsCatalogNames.ClickHighlightDurationMs] = 50,
        [SettingsCatalogNames.DaemonActivationDebounceMs] = 10,
        [SettingsCatalogNames.DrawingDefaultThickness] = .5m,
        [SettingsCatalogNames.DrawingEraserSize] = .5m,
        [SettingsCatalogNames.DrawingFontWeight] = 100,
        [SettingsCatalogNames.DrawingHighlighterOpacity] = .05m,
        [SettingsCatalogNames.DrawingMaxThickness] = .5m,
        [SettingsCatalogNames.DrawingMinThickness] = .5m,
        [SettingsCatalogNames.DrawingReplayStepMs] = 50,
        [SettingsCatalogNames.DrawingUndoLimit] = 10,
        [SettingsCatalogNames.InputHudDisplayMs] = 100,
        [SettingsCatalogNames.InputHudFadeMs] = 50,
        [SettingsCatalogNames.OverlayLaserFadeMs] = 50,
        [SettingsCatalogNames.OverlayLaserHoldMs] = 100,
        [SettingsCatalogNames.OverlayNoticeMs] = 100,
        [SettingsCatalogNames.OverlayPaletteNoticeMs] = 100,
        [SettingsCatalogNames.OverlayToastMs] = 100,
        [SettingsCatalogNames.SessionAutoCompressThresholdKb] = 10,
        [SettingsCatalogNames.SessionAutosaveFailureBackoffMs] = 500,
        [SettingsCatalogNames.SessionAutosaveIdleMs] = 500,
        [ToolbarNames.ScaleSetting] = ToolbarNames.ScaleStep
    };

    internal static (decimal Min, decimal Max, decimal Step) Of( string section, string key )
    {
        var range = SettingRange.Of( section, key );

        return (range?.Minimum ?? int.MinValue, range?.Maximum ?? int.MaxValue, Steps.GetValueOrDefault( $"{section}.{key}", 1 ));
    }
}
