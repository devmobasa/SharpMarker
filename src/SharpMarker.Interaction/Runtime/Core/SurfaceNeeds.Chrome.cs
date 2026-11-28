using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Chrome;

namespace SharpMarker.Interaction.Runtime.Core;

/// <summary>Where the status line, its band and the toolbar are laid out, and what floating chrome and the pills keep clear of.</summary>
internal interface IChromeObstacles
{
    Rect2? StatusLayoutBounds { get; }

    Rect2? StatusBandBounds { get; }

    /// <summary>Where the toolbar rests on screen; empty while it shows nothing.</summary>
    Rect2? ToolbarBounds { get; }

    /// <summary>The floating chrome's current drawn geometry, refreshed before the dependent badge chooses its position.</summary>
    IReadOnlyList<Rect2> FloatingObstacles { get; }

    IReadOnlyList<Rect2> RestingObstacles { get; }

    /// <summary>What a floating piece keeps clear of besides itself.</summary>
    IReadOnlyList<Rect2> RestingObstaclesBesides( ISurface surface );

    IReadOnlyList<Rect2> PillObstacles( ISurface subject, List<Rect2> obstacles );
}

/// <summary>The menus a piece of chrome opens from itself: a toolbar popup anchored to it, the radial menu and the colour picker.</summary>
internal interface IChromeMenus
{
    /// <summary>A standalone toolbar popup anchored to the chrome that opened it.</summary>
    Outcome OpenStatusMenu( string pane, Rect2 anchor );

    Outcome OpenRadialMenu( Point2 at );

    Outcome OpenColorPicker( Rect2 anchor );
}

/// <summary>The status line, its options and the band at its end, and whether the zoom pill and the Frozen chip are wanted.</summary>
internal interface IStatusChrome
{
    /// <summary>The status line while it or a notice shows; none while the review screen shows its own.</summary>
    StatusVisual? Status { get; }

    /// <summary>The status line itself is on; a notice shown alone never takes clicks.</summary>
    bool StatusVisible { get; }

    PresentationConfig StatusBarOptions { get; }

    /// <summary>The status line is on and the review screen, which has its own, is not open.</summary>
    bool StatusBarAvailable { get; }

    /// <summary>A delivery chip or a notice's toast holds the status band's right end.</summary>
    bool StatusBandBusy { get; }

    /// <summary>A chrome mode hides the status line, and with it the zoom pill and the corner badge.</summary>
    bool ChromeHidesStatus { get; }

    bool FrozenChipVisible { get; }

    bool ZoomPillVisible { get; }
}

/// <summary>The view's zoom and whether it is locked.</summary>
internal interface IViewZoom
{
    float Zoom { get; }

    bool ZoomLocked { get; }
}

/// <summary>Whether the corner badge shows the board and page, the zoom or both, and where it sits.</summary>
internal interface ICornerBadge
{
    bool BoardHints { get; }

    bool FloatingBadgeShown { get; }

    bool CornerBadgeShown { get; }

    bool ZoomInBadge { get; }

    BadgePosition FloatingBadgePosition { get; }
}
