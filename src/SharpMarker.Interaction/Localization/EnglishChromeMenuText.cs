using SharpMarker.Config;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Replay;

namespace SharpMarker.Interaction.Localization;

public sealed class EnglishChromeMenuText : ChromeMenuText
{
    public EnglishChromeMenuText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        Zoom = transform( "Zoom pill" );
        Toolbar = transform( "Toolbar" );
        Badge = transform( "Board badge" );
        OnlyZoomed = transform( "Show only while zoomed" );
        HideZoom = transform( "Hide zoom pill" );
        Timer = transform( "Presenter timer" );
        TimerStart = transform( "Start" );
        TimerPause = transform( "Pause" );
        TimerReset = transform( "Reset" );
        TimerCustom = transform( "Set time\u2026" );
        TimerPrompt = transform( "Minutes, 1 to 600. Enter sets the timer, Escape cancels." );
        HideTimer = transform( "Hide presenter timer" );
        TimerSettings = transform( "Presenter timer settings\u2026" );
        RestoreTimer = transform( "Timer hidden and still running. In the command palette, run Show presenter timer to show it." );
        _timerMinutes = transform( "{0} min" );
        RecordingWarning = transform( "Everything on screen is recorded. Cover private content before it appears. Press Escape to stop and save." );
        RecordingStart = transform( "Start" );
        RecordingCancel = transform( "Cancel" );
        ReplayRangeTitle = transform( "Replay range" );
        ReplayFormatTitle = transform( "Save as" );
        ReplayScopeTitle = transform( "Replay what" );
        _replayThisPage = transform( "This page" );
        _replayThisBoard = transform( "This board" );
        ReplaySpeedTitle = transform( "Replay speed" );
        ReplayMoreTitle = transform( "Replay options" );
        ReplayKeysTitle = transform( "Replay keys" );
        ReplayKeys =
        [
            (transform( "Play or pause" ), ReplayKeyNames.PlayOrPause),
            (transform( "Step back or forward" ), ReplayKeyNames.Step),
            (transform( "Go to the range's start or end" ), ReplayKeyNames.RangeEnds),
            (transform( "Set range start here" ), ReplayKeyNames.SetStart),
            (transform( "Set range end here" ), ReplayKeyNames.SetEnd),
            (transform( "Cut out a section" ), ReplayKeyNames.Cut),
            (transform( "Save the range" ), ReplayKeyNames.Save),
            (transform( "Save and copy the file" ), ReplayKeyNames.Copy),
            (transform( "Show these keys" ), ReplayKeyNames.Keys),
            (transform( "Close" ), ReplayKeyNames.Close)
        ];
        ReplayMoreOptions = transform( "More options" );
        ReplayPacingTitle = transform( "Pacing" );
        ReplayHoldFirstTitle = transform( "Hold first frame" );
        ReplayHoldLastTitle = transform( "Hold last frame" );
        ReplaySizeTitle = transform( "Video size" );
        ReplayLivePageTitle = transform( "Live page background" );
        ReplayTransitionTitle = transform( "Between pages" );
        ReplayCut = transform( "Cut from here" );
        ReplayCutEnd = transform( "Cut to here" );
        ReplayCutRestore = transform( "Restore" );
        _replayHardCut = transform( "Hard cut" );
        _replayFadeBlack = transform( "Fade to black" );
        _replayFadeWhite = transform( "Fade to white" );
        ReplayAnimateStrokes = transform( "Animate strokes" );
        ReplaySettingsLink = transform( "Replay settings…" );
        _replayOption = transform( "{0}: {1}" );
        _replaySeconds = transform( "{0} s" );
        _replayEven = transform( "Even steps" );
        _replayRealTiming = transform( "Real timing" );
        _replayAutomatic = transform( "Automatic" );
        _replayScreen = transform( "Screen" );
        _replayWhite = transform( "White" );
        _replayBlack = transform( "Black" );
        _replayTransparent = transform( "Transparent (GIF only)" );
        ReplaySave = transform( "Save" );
        _replayEverything = transform( "Everything" );
        _replayLastSteps = transform( "Last {0} steps" );
        _replayLastMinutes = transform( "Last {0} minutes" );
        _replaySincePause = transform( "Since last pause" );
        _replayBetweenMarks = transform( "Between marks" );
        _replayFit = transform( "Fit to {0} s" );
        _replaySinceClear = transform( "Since last clear" );
        _replayCustom = transform( "Custom" );
        _replayReadout = transform( "{0} of {1} steps · {2} s" );
        HideStatus = transform( "Hide status bar" );
        HideBadge = transform( "Hide board badge" );
        HideHud = transform( "Hide input HUD" );
        HideItem = transform( "Hide from this layout" );
        Shortcut = transform( "Change shortcut\u2026" );
        Options = transform( "Tool options\u2026" );
        ZoomSettings = transform( "Zoom pill settings\u2026" );
        StatusSettings = transform( "Status bar settings\u2026" );
        ToolbarSettings = transform( "Toolbar settings\u2026" );
        BadgeSettings = transform( "Board badge settings\u2026" );
        Display = transform( "Display" );
        Full = transform( "Full" );
        Micro = transform( "Micro" );
        Hidden = transform( "Hidden" );
        ShortcutHints = transform( "Shortcut hints" );
        Size = transform( "Size" );
        ResetSize = transform( "Reset size" );
        RestoreZoom = transform( "Zoom pill hidden. In the command palette, run Show zoom pill to show it again." );
        RestoreStatus = transform( "Status bar hidden. In the command palette, run Show status bar to show it again." );
        RestoreBadge = transform( "Board badge hidden. In the command palette, run Show floating board/page badge to show it again." );
        RestoreHud = transform( "Input HUD hidden. In the command palette, run Show input HUD to show it again." );
    }

    public override string Zoom { get; }

    public override string Toolbar { get; }

    public override string Badge { get; }

    public override string OnlyZoomed { get; }

    public override string HideZoom { get; }

    public override string Timer { get; }

    public override string TimerStart { get; }

    public override string TimerPause { get; }

    public override string TimerReset { get; }

    public override string TimerCustom { get; }

    public override string TimerPrompt { get; }

    public override string HideTimer { get; }

    public override string TimerSettings { get; }

    public override string RestoreTimer { get; }

    private readonly string _timerMinutes;

    private readonly string _replayEverything;

    private readonly string _replayLastSteps;

    private readonly string _replayOption;

    private readonly string _replayHardCut;

    private readonly string _replayFadeBlack;

    private readonly string _replayFadeWhite;

    private readonly string _replaySeconds;

    private readonly string _replayEven;

    private readonly string _replayRealTiming;

    private readonly string _replayAutomatic;

    private readonly string _replayScreen;

    private readonly string _replayWhite;

    private readonly string _replayBlack;

    private readonly string _replayTransparent;

    private readonly string _replayThisPage;

    private readonly string _replayThisBoard;

    private readonly string _replayLastMinutes;

    private readonly string _replaySincePause;

    private readonly string _replayBetweenMarks;

    private readonly string _replayFit;

    private readonly string _replaySinceClear;

    private readonly string _replayCustom;

    private readonly string _replayReadout;

    public override string RecordingWarning { get; }

    public override string RecordingStart { get; }

    public override string RecordingCancel { get; }

    public override string ReplayRangeTitle { get; }

    public override string ReplayFormatTitle { get; }

    public override string ReplayScopeTitle { get; }

    public override string ReplaySpeedTitle { get; }

    public override string ReplayMoreTitle { get; }

    public override string ReplayKeysTitle { get; }

    public override IReadOnlyList<(string Action, string Keys)> ReplayKeys { get; }

    public override string ReplayPacingTitle { get; }

    public override string ReplayHoldFirstTitle { get; }

    public override string ReplayHoldLastTitle { get; }

    public override string ReplaySizeTitle { get; }

    public override string ReplayLivePageTitle { get; }

    public override string ReplayTransitionTitle { get; }

    public override string ReplayCut { get; }

    public override string ReplayCutEnd { get; }

    public override string ReplayCutRestore { get; }

    public override string ReplayTransitionName( ReplayPageTransition transition ) => transition switch
    {
        ReplayPageTransition.FadeBlack => _replayFadeBlack,
        ReplayPageTransition.FadeWhite => _replayFadeWhite,
        _ => _replayHardCut
    };

    public override string ReplayAnimateStrokes { get; }

    public override string ReplaySettingsLink { get; }

    public override string ReplayOption( string title, string value ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _replayOption, title, value );

    public override string ReplaySeconds( int seconds ) => string.Format( System.Globalization.CultureInfo.InvariantCulture, _replaySeconds, seconds );

    public override string ReplayPacingName( ReplayPacing pacing ) => pacing == ReplayPacing.RealTiming ? _replayRealTiming : _replayEven;

    public override string ReplaySizeName( ReplaySize size ) => size switch
    {
        ReplaySize.Screen => _replayScreen,
        ReplaySize.P1080 => "1080p",
        ReplaySize.P720 => "720p",
        ReplaySize.P540 => "540p",
        _ => _replayAutomatic
    };

    public override string ReplayLivePageName( ReplayLivePage page ) => page switch
    {
        ReplayLivePage.Black => _replayBlack,
        ReplayLivePage.Transparent => _replayTransparent,
        _ => _replayWhite
    };

    public override string ReplayScopeName( ReplayScope scope ) => scope == ReplayScope.Board ? _replayThisBoard : _replayThisPage;

    public override string ReplaySave { get; }


    public override string ReplayMoreOptions { get; }

    public override string ReplayRangeName( ReplayRange range, int steps, int minutes ) => range switch
    {
        ReplayRange.LastSteps => string.Format( System.Globalization.CultureInfo.InvariantCulture, _replayLastSteps, steps ),
        ReplayRange.LastMinutes => string.Format( System.Globalization.CultureInfo.InvariantCulture, _replayLastMinutes, minutes ),
        ReplayRange.SincePause => _replaySincePause,
        ReplayRange.SinceClear => _replaySinceClear,
        ReplayRange.BetweenMarks => _replayBetweenMarks,
        ReplayRange.Custom => _replayCustom,
        _ => _replayEverything
    };

    public override string ReplaySpeedName( ReplaySpeed speed ) => speed switch
    {
        ReplaySpeed.Half => "0.5×",
        ReplaySpeed.Double => "2×",
        ReplaySpeed.Quadruple => "4×",
        ReplaySpeed.Normal => "1×",
        _ => string.Format( System.Globalization.CultureInfo.InvariantCulture, _replayFit, ReplaySpeeds.FitSeconds( speed ) )
    };

    public override string ReplayReadout( int steps, int total, int seconds ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _replayReadout, steps, total, seconds );

    public override string TimerMinutes( int minutes ) => string.Format( System.Globalization.CultureInfo.InvariantCulture, _timerMinutes, minutes );

    public override string HideStatus { get; }

    public override string HideBadge { get; }

    public override string HideHud { get; }

    public override string HideItem { get; }

    public override string Shortcut { get; }

    public override string Options { get; }

    public override string ZoomSettings { get; }

    public override string StatusSettings { get; }

    public override string ToolbarSettings { get; }

    public override string BadgeSettings { get; }

    public override string Display { get; }

    public override string Full { get; }

    public override string Micro { get; }

    public override string Hidden { get; }

    public override string ShortcutHints { get; }

    public override string Size { get; }

    public override string ResetSize { get; }

    public override string RestoreZoom { get; }

    public override string RestoreStatus { get; }

    public override string RestoreBadge { get; }

    public override string RestoreHud { get; }
}
