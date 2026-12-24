using SharpMarker.Config;
using SharpMarker.Configurator.Model;

namespace SharpMarker.Configurator.Tests;

/// <summary>The step of one click in the number box of each setting. The sliders bring their own steps.</summary>
public sealed class SettingStepTests
{
    private static readonly Dictionary<string, decimal> StepsOtherThanOne = new( StringComparer.Ordinal )
    {
        ["boards.peekDelayMs"] = 10m,
        ["clickHighlight.durationMs"] = 50m,
        ["daemon.activationDebounceMs"] = 10m,
        ["drawing.defaultThickness"] = 0.5m,
        ["drawing.eraserSize"] = 0.5m,
        ["drawing.fontWeight"] = 100m,
        ["drawing.highlighterOpacity"] = 0.05m,
        ["drawing.maxThickness"] = 0.5m,
        ["drawing.minThickness"] = 0.5m,
        ["drawing.replayStepMs"] = 50m,
        ["drawing.undoLimit"] = 10m,
        ["inputHud.displayMs"] = 100m,
        ["inputHud.fadeMs"] = 50m,
        ["overlay.laserFadeMs"] = 50m,
        ["overlay.laserHoldMs"] = 100m,
        ["overlay.noticeMs"] = 100m,
        ["overlay.paletteNoticeMs"] = 100m,
        ["overlay.toastMs"] = 100m,
        ["session.autoCompressThresholdKb"] = 10m,
        ["session.autosaveFailureBackoffMs"] = 500m,
        ["session.autosaveIdleMs"] = 500m,
        ["toolbar.scale"] = 0.1m
    };

    [Fact]
    public void OnlyTheNamedSettingsHaveAClickStepOtherThanOne( )
    {
        var defaults = new AppConfig( );

        var steps = SettingsJson.Sections
            .SelectMany( section => SettingsJson.Serialize( defaults, section ).Select( setting => (Section: section, setting.Key) ) )
            .Where( setting => SettingRange.Of( setting.Section, setting.Key ) is not null )
            .Select( setting => (Path: $"{setting.Section}.{setting.Key}", SettingRanges.Of( setting.Section, setting.Key ).Step) )
            .Where( setting => setting.Step != 1 )
            .ToDictionary( setting => setting.Path, setting => setting.Step, StringComparer.Ordinal );

        Assert.Equal( StepsOtherThanOne, steps );
    }
}
