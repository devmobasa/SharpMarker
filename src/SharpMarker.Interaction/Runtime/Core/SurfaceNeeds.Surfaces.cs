namespace SharpMarker.Interaction.Runtime.Core;

// What each panel surface takes: the needs it uses and no others. The panel context implements every one of them and the palette context
// the command panel's, so a surface reaches only what its own list names.

/// <summary>What the board and page badge in the corner uses.</summary>
internal interface IBoardBadgeContext : IPanelBasics, IPanelPlacement, IChromeObstacles, IChromeMenus, IDocumentGlance, IViewZoom, ICornerBadge,
    IActivityRows
{
}

/// <summary>What the replay player's bar uses.</summary>
internal interface IReplayBarContext : IPanelBasics, IPanelPlacement, IPanelCommands, IChromeMenus, IReplayControls
{
}

/// <summary>What the operations' activity list uses.</summary>
internal interface IActivityContext : IPanelBasics, IPanelPlacement, IPanelCommands, IChromeObstacles, IStatusChrome, IActivityRows
{
}

/// <summary>What the card that offers to start a recording uses.</summary>
internal interface IRecordingStartContext : IPanelBasics, IPanelPlacement, IRecordingControls
{
}

/// <summary>What the font picker uses.</summary>
internal interface IFontPickerContext : IPanelBasics, IPanelPlacement, IPanelCommands, IFontChoice
{
}

/// <summary>What the zoom pill uses.</summary>
internal interface IZoomPillContext : IPanelBasics, IPanelCommands, IChromeObstacles, IChromeMenus, IStatusChrome, IStateRevisions, IViewZoom,
    IFontChoice
{
    Domain.SceneId PanPage { get; }

    bool PillPanAvailable { get; }

    bool PillPanRelevant { get; }

    bool MotionReduced { get; }

    bool CanMovePillView( Domain.Vector2 delta );

    Outcome MovePillView( Domain.Vector2 delta );

    void SettlePillView( );
}

/// <summary>What the find bar places itself by: the free area, the toolbar it keeps clear of and the text layout.</summary>
internal interface IFindPlacement : IPanelBasics, IPanelPlacement
{
}
