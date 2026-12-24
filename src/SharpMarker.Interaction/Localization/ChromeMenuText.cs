using System.Collections.Immutable;
using System.Globalization;
using SharpMarker.Config;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Localization;

/// <summary>Quick options on chrome, shared by the standalone toolbar popups.</summary>
public sealed partial class ChromeMenuText
{
    public required string Zoom { get; init; }

    public required string Toolbar { get; init; }

    public required string Badge { get; init; }

    public required string OnlyZoomed { get; init; }

    public required string HideZoom { get; init; }

    public required string Timer { get; init; }

    public required string TimerStart { get; init; }

    public required string TimerPause { get; init; }

    public required string TimerReset { get; init; }

    public required string TimerCustom { get; init; }

    public required string TimerPrompt { get; init; }

    public required string HideTimer { get; init; }

    public required string TimerSettings { get; init; }

    public required string RestoreTimer { get; init; }

    public required string TimerMinutesFormat { get; init; }

    public required string RecordingWarning { get; init; }

    public required string RecordingStart { get; init; }

    public required string RecordingCancel { get; init; }

    public required string ReplayRangeTitle { get; init; }

    public required string ReplayFormatTitle { get; init; }

    public required string ReplaySave { get; init; }

    public required string ReplayMoreOptions { get; init; }

    public required string ReplayScopeTitle { get; init; }

    public required string ReplayThisPage { get; init; }

    public required string ReplayThisBoard { get; init; }

    public required string ReplaySpeedTitle { get; init; }

    public required string ReplayMoreTitle { get; init; }

    public required string ReplayKeysTitle { get; init; }

    /// <summary>What each key of the replay bar does, and the key.</summary>
    public required ImmutableArray<(string Action, string Keys)> ReplayKeys { get; init; }

    public required string ReplayPacingTitle { get; init; }

    public required string ReplayHoldFirstTitle { get; init; }

    public required string ReplayHoldLastTitle { get; init; }

    public required string ReplaySizeTitle { get; init; }

    public required string ReplayLivePageTitle { get; init; }

    public required string ReplayTransitionTitle { get; init; }

    public required string ReplayCut { get; init; }

    public required string ReplayCutEnd { get; init; }

    public required string ReplayCutRestore { get; init; }

    public required string ReplayHardCut { get; init; }

    public required string ReplayFadeBlack { get; init; }

    public required string ReplayFadeWhite { get; init; }

    public required string ReplayAnimateStrokes { get; init; }

    public required string ReplaySettingsLink { get; init; }

    public required string ReplayOptionFormat { get; init; }

    public required string ReplaySecondsFormat { get; init; }

    public required string ReplayEven { get; init; }

    public required string ReplayRealTiming { get; init; }

    public required string ReplayAutomatic { get; init; }

    public required string ReplayScreen { get; init; }

    public required string ReplayWhite { get; init; }

    public required string ReplayBlack { get; init; }

    public required string ReplayTransparent { get; init; }

    public required string ReplayEverything { get; init; }

    public required string ReplayLastStepsFormat { get; init; }

    public required string ReplayLastMinutesFormat { get; init; }

    public required string ReplaySincePause { get; init; }

    public required string ReplayBetweenMarks { get; init; }

    public required string ReplayFitFormat { get; init; }

    public required string ReplaySinceClear { get; init; }

    public required string ReplayCustom { get; init; }

    public required string ReplayReadoutFormat { get; init; }

    public required string HideStatus { get; init; }

    public required string HideBadge { get; init; }

    public required string HideHud { get; init; }

    public required string HideItem { get; init; }

    public required string Shortcut { get; init; }

    public required string Options { get; init; }

    public required string ZoomSettings { get; init; }

    public required string StatusSettings { get; init; }

    public required string ToolbarSettings { get; init; }

    public required string BadgeSettings { get; init; }

    /// <summary>Heads the choice between the full, the micro and the hidden toolbar.</summary>
    public required string Display { get; init; }

    public required string Full { get; init; }

    public required string Micro { get; init; }

    public required string Hidden { get; init; }

    public required string ShortcutHints { get; init; }

    public required string Size { get; init; }

    public required string ResetSize { get; init; }

    public required string RestoreZoom { get; init; }

    public required string RestoreStatus { get; init; }

    public required string RestoreBadge { get; init; }

    public required string RestoreHud { get; init; }

    /// <summary>Minutes and seconds, with hours once there are any, as a long recording must not seem to start again.</summary>
    public static string RecordingClock( TimeSpan elapsed )
    {
        var clock = elapsed.ToString( @"mm\:ss", CultureInfo.InvariantCulture );

        return elapsed.TotalHours < 1 ? clock : ( int ) elapsed.TotalHours + ":" + clock;
    }

    public string ReplayScopeName( ReplayScope scope ) => scope == ReplayScope.Board ? ReplayThisBoard : ReplayThisPage;

    public string ReplayOption( string title, string value ) =>
        string.Format( CultureInfo.InvariantCulture, ReplayOptionFormat, title, value );

    public string ReplaySeconds( int seconds ) =>
        string.Format( CultureInfo.InvariantCulture, ReplaySecondsFormat, seconds );

    public string ReplayPacingName( ReplayPacing pacing ) => pacing == ReplayPacing.RealTiming ? ReplayRealTiming : ReplayEven;

    public string ReplaySizeName( ReplaySize size ) => size switch
    {
        ReplaySize.Screen => ReplayScreen,
        ReplaySize.P1080 => "1080p",
        ReplaySize.P720 => "720p",
        ReplaySize.P540 => "540p",
        _ => ReplayAutomatic
    };

    public string ReplayLivePageName( ReplayLivePage page ) => page switch
    {
        ReplayLivePage.Black => ReplayBlack,
        ReplayLivePage.Transparent => ReplayTransparent,
        _ => ReplayWhite
    };

    public string ReplayTransitionName( ReplayPageTransition transition ) => transition switch
    {
        ReplayPageTransition.FadeBlack => ReplayFadeBlack,
        ReplayPageTransition.FadeWhite => ReplayFadeWhite,
        _ => ReplayHardCut
    };

    public string ReplayRangeName( ReplayRange range, int steps, int minutes ) => range switch
    {
        ReplayRange.LastSteps => string.Format( CultureInfo.InvariantCulture, ReplayLastStepsFormat, steps ),
        ReplayRange.LastMinutes => string.Format( CultureInfo.InvariantCulture, ReplayLastMinutesFormat, minutes ),
        ReplayRange.SincePause => ReplaySincePause,
        ReplayRange.SinceClear => ReplaySinceClear,
        ReplayRange.BetweenMarks => ReplayBetweenMarks,
        ReplayRange.Custom => ReplayCustom,
        _ => ReplayEverything
    };

    public string ReplaySpeedName( ReplaySpeed speed ) => speed switch
    {
        ReplaySpeed.Half => "0.5×",
        ReplaySpeed.Double => "2×",
        ReplaySpeed.Quadruple => "4×",
        ReplaySpeed.Normal => "1×",
        _ => string.Format( CultureInfo.InvariantCulture, ReplayFitFormat, ReplayFitTimes.FitSeconds( speed ) )
    };

    public string ReplayReadout( int steps, int total, int seconds ) =>
        string.Format( CultureInfo.InvariantCulture, ReplayReadoutFormat, steps, total, seconds );

    public string TimerMinutes( int minutes ) =>
        string.Format( CultureInfo.InvariantCulture, TimerMinutesFormat, minutes );
}
