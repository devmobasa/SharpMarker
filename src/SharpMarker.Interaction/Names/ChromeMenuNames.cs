namespace SharpMarker.Interaction.Names;

/// <summary>Private popup panes and actions; the catalogue's commands remain the public command interface.</summary>
internal static class ChromeMenuNames
{
    internal const string PanePrefix = "chrome-";

    internal const string Zoom = "chrome-zoom";

    internal const string Toolbar = "chrome-toolbar";

    internal const string LayoutHeading = "heading:layout";

    internal const string DisplayHeading = "heading:display";

    internal const string PositionHeading = "heading:position";

    internal const string HiddenToast = "toast:toolbar-item-hidden";

    internal const string UndoHide = "undo-hide";

    internal const string Badge = "chrome-badge";

    internal const string Hud = "chrome-hud";

    internal const string Timer = "chrome-timer";

    internal const string ReplayScope = "chrome-replay-scope";

    internal const string ReplayRange = "chrome-replay-range";

    internal const string ReplayFormat = "chrome-replay-format";

    internal const string ReplaySpeed = "chrome-replay-speed";

    internal const string ReplayMore = "chrome-replay-more";

    internal const string ReplayKeys = "chrome-replay-keys";

    internal const string ReplayPacing = "chrome-replay-pacing";

    internal const string ReplayHoldFirst = "chrome-replay-hold-first";

    internal const string ReplayHoldLast = "chrome-replay-hold-last";

    internal const string ReplaySize = "chrome-replay-size";

    internal const string ReplayLivePage = "chrome-replay-live-page";

    internal const string ReplayTransition = "chrome-replay-transition";

    private const string ReplayPanePrefix = "chrome-replay-";

    private const string ReplayChoicePrefix = "chrome:replay-";

    internal const string ReplayChooseScope = "chrome:replay-scope:";

    internal const string ReplayChooseRange = "chrome:replay-range:";

    internal const string ReplayChooseFormat = "chrome:replay-format:";

    internal const string ReplayChooseSpeed = "chrome:replay-speed:";

    internal const string ReplayToggleAnimate = "chrome:replay-animate";

    internal const string ReplayChoosePacing = "chrome:replay-pacing:";

    internal const string ReplayChooseHoldFirst = "chrome:replay-hold-first:";

    internal const string ReplayChooseHoldLast = "chrome:replay-hold-last:";

    internal const string ReplayChooseSize = "chrome:replay-size:";

    internal const string ReplayChooseLivePage = "chrome:replay-live-page:";

    internal const string ReplayChooseTransition = "chrome:replay-transition:";

    internal const string TimerToggle = "chrome:timer-toggle";

    internal const string TimerReset = "chrome:timer-reset";

    internal const string TimerCustom = "chrome:timer-custom";

    internal const string TimerMinutes = "chrome:timer-minutes:";

    internal const string TimerPosition = "chrome:timer-position:";

    internal const string HideTimer = "chrome:hide-timer";

    internal static readonly int[] TimerLengths = [5, 10, 15, 20, 30, 45, 60];

    internal const string Item = "chrome-item:";

    internal const string Action = "chrome:";

    internal const string ZoomLevel = "chrome:zoom:";

    internal const string ZoomPosition = "chrome:zoom-position:";

    internal const string BadgePosition = "chrome:badge-position:";

    internal const string OnlyZoomed = "chrome:only-zoomed";

    internal const string HideZoom = "chrome:hide-zoom";

    internal const string HideStatus = "chrome:hide-status";

    internal const string HideBadge = "chrome:hide-badge";

    internal const string HideHud = "chrome:hide-hud";

    internal const string HideItem = "chrome:hide-item:";

    internal const string Shortcut = "chrome:shortcut:";

    internal const string Options = "chrome:options";

    internal const string Settings = "chrome:settings:";

    internal const string Display = "chrome:display:";

    internal const string Icons = "chrome:icons";

    internal const string Hints = "chrome:hints";

    internal const string ToolbarSize = "chrome:toolbar-size";

    internal const string DefaultSize = "chrome:default-size";

    internal static readonly float[] ZoomLevels = [1, 1.5f, 2, 4];

    internal static bool IsPane( string pane ) => pane.StartsWith( PanePrefix, StringComparison.Ordinal );

    internal static bool IsReplayPane( string pane ) => pane.StartsWith( ReplayPanePrefix, StringComparison.Ordinal );

    internal static bool IsReplayChoice( string command ) => command.StartsWith( ReplayChoicePrefix, StringComparison.Ordinal );

    internal static readonly int[] ReplayHoldFirstChoices = [0, 1, 2, 5];

    internal static readonly int[] ReplayHoldLastChoices = [0, 1, 2, 5, 10];
}
