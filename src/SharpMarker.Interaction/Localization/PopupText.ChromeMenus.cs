using SharpMarker.Config;

namespace SharpMarker.Interaction.Localization;

public abstract partial class PopupText
{
    public abstract ChromeMenuText Chrome { get; }
}

public sealed partial class EnglishPopupText
{
    public override ChromeMenuText Chrome { get; }
}

public sealed partial class SimplifiedChinesePopupText
{
    public override ChromeMenuText Chrome { get; } = new SimplifiedChineseChromeMenuText( );
}

/// <summary>Quick options on chrome, shared by the standalone toolbar popups.</summary>
public abstract class ChromeMenuText
{
    public abstract string Zoom { get; }

    public abstract string Toolbar { get; }

    public abstract string Badge { get; }

    public abstract string OnlyZoomed { get; }

    public abstract string HideZoom { get; }

    public abstract string Timer { get; }

    public abstract string TimerStart { get; }

    public abstract string TimerPause { get; }

    public abstract string TimerReset { get; }

    public abstract string TimerCustom { get; }

    public abstract string TimerPrompt { get; }

    public abstract string HideTimer { get; }

    public abstract string TimerSettings { get; }

    public abstract string RestoreTimer { get; }

    public abstract string RecordingWarning { get; }

    public abstract string RecordingStart { get; }

    public abstract string RecordingCancel { get; }

    /// <summary>Minutes and seconds, with hours once there are any, as a long recording must not seem to start again.</summary>
    public static string RecordingClock( TimeSpan elapsed )
    {
        var clock = elapsed.ToString( @"mm\:ss", System.Globalization.CultureInfo.InvariantCulture );

        return elapsed.TotalHours < 1 ? clock : ( int ) elapsed.TotalHours + ":" + clock;
    }

    public abstract string ReplayRangeTitle { get; }

    public abstract string ReplayFormatTitle { get; }

    public abstract string ReplaySave { get; }


    public abstract string ReplayMoreOptions { get; }

    public abstract string ReplayScopeTitle { get; }

    public abstract string ReplaySpeedTitle { get; }

    public abstract string ReplayScopeName( ReplayScope scope );

    public abstract string ReplayMoreTitle { get; }

    public abstract string ReplayKeysTitle { get; }

    /// <summary>What each key of the replay bar does, and the key.</summary>
    public abstract IReadOnlyList<(string Action, string Keys)> ReplayKeys { get; }

    public abstract string ReplayPacingTitle { get; }

    public abstract string ReplayHoldFirstTitle { get; }

    public abstract string ReplayHoldLastTitle { get; }

    public abstract string ReplaySizeTitle { get; }

    public abstract string ReplayLivePageTitle { get; }

    public abstract string ReplayTransitionTitle { get; }

    public abstract string ReplayCut { get; }

    public abstract string ReplayCutEnd { get; }

    public abstract string ReplayCutRestore { get; }

    public abstract string ReplayAnimateStrokes { get; }

    public abstract string ReplaySettingsLink { get; }

    public abstract string ReplayOption( string title, string value );

    public abstract string ReplaySeconds( int seconds );

    public abstract string ReplayPacingName( ReplayPacing pacing );

    public abstract string ReplaySizeName( ReplaySize size );

    public abstract string ReplayLivePageName( ReplayLivePage page );

    public abstract string ReplayTransitionName( ReplayPageTransition transition );

    public abstract string ReplayRangeName( ReplayRange range, int steps, int minutes );

    public abstract string ReplaySpeedName( ReplaySpeed speed );

    public abstract string ReplayReadout( int steps, int total, int seconds );

    public abstract string TimerMinutes( int minutes );

    public abstract string HideStatus { get; }

    public abstract string HideBadge { get; }

    public abstract string HideHud { get; }

    public abstract string HideItem { get; }

    public abstract string Shortcut { get; }

    public abstract string Options { get; }

    public abstract string ZoomSettings { get; }

    public abstract string StatusSettings { get; }

    public abstract string ToolbarSettings { get; }

    public abstract string BadgeSettings { get; }

    /// <summary>Heads the choice between the full, the micro and the hidden toolbar.</summary>
    public abstract string Display { get; }

    public abstract string Full { get; }

    public abstract string Micro { get; }

    public abstract string Hidden { get; }

    public abstract string ShortcutHints { get; }

    public abstract string Size { get; }

    public abstract string ResetSize { get; }

    public abstract string RestoreZoom { get; }

    public abstract string RestoreStatus { get; }

    public abstract string RestoreBadge { get; }

    public abstract string RestoreHud { get; }
}
