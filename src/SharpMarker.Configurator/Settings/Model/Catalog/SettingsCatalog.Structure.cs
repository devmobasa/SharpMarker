using System.Collections.Concurrent;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Model;

/// <summary>
/// A row's place and prerequisites. <paramref name="Requires"/> is the switch it needs on, below which it is indented; runtime seeds explain
/// use without dimming their children. <see cref="Choice"/> is a choice it needs set to one value, as PDF export's custom size needs the
/// Custom page size; it dims the row while the choice holds another value, without indenting it.
/// </summary>
internal sealed record SettingStructure( string Group, string? Requires = null, bool RuntimeSeed = false )
{
    public ChoicePrerequisite? Choice { get; init; }
}

/// <summary>A choice a row needs, by its key, and the value it must hold, as the choice stores it.</summary>
internal sealed record ChoicePrerequisite( string Parent, string Token );

internal static partial class SettingsCatalog
{
    private static readonly string[] GroupOrder =
    [
        StructureNames.Opening, StructureNames.Monitors, StructureNames.General, StructureNames.Tablet, StructureNames.Saving, StructureNames.Restoring,
        StructureNames.SessionFiles, StructureNames.Appearance, StructureNames.Status, StructureNames.Badges,
        StructureNames.StatusLook, StructureNames.Zoom,
        StructureNames.Ink, StructureNames.Shapes, StructureNames.Text, StructureNames.Eraser, StructureNames.Recognition,
        StructureNames.History, StructureNames.Replay, StructureNames.Gestures, StructureNames.Menus, StructureNames.Messages,
        StructureNames.Spotlight, StructureNames.Presenter,
        StructureNames.Help, StructureNames.Laser, StructureNames.Delivery, StructureNames.TextRecognition, StructureNames.Region, StructureNames.Contents,
        StructureNames.Position, StructureNames.Paper, StructureNames.Labels, StructureNames.Updates, StructureNames.Advanced
    ];

    /// <summary>Each row's structure once it was asked for; tests on other threads read the catalog too.</summary>
    private static readonly ConcurrentDictionary<(string Section, string Key), SettingStructure> Structures = new( );

    internal static int OrderOf( string group ) => Array.IndexOf( GroupOrder, group );

    /// <summary>A row's place and prerequisites, worked out once per row: every refresh of the counts asks again for each changed row.</summary>
    internal static SettingStructure Structure( string section, string key ) =>
        Structures.GetOrAdd( (section, key), static row => Describe( row.Section, row.Key ) );

    private static SettingStructure Describe( string section, string key ) =>
        SwitchStructure( section, key ) with { Choice = ChoicePrerequisites.GetValueOrDefault( section + ConfiguratorFieldNames.Separator + key ) };

    /// <summary>A row's place and the switch it needs, if any.</summary>
    private static SettingStructure SwitchStructure( string section, string key )
    {
        var group = GroupOf( section, key );
        var requires = Prerequisites.GetValueOrDefault( section + ConfiguratorFieldNames.Separator + key );
        if ( requires is not null )
        {
            return new( group, requires, RuntimeParents.Contains( section + ConfiguratorFieldNames.Separator + requires ) );
        }

        if ( section is ConfiguratorSections.InputHud or ConfiguratorSections.ClickHighlight && key != StructureNames.Enabled )
        {
            return new( group, StructureNames.Enabled, true );
        }

        if ( IsZoomSetting( section, key ) )
        {
            return new( group, ZoomPillNames.ShowKey, true );
        }

        if ( IsStatusSetting( section, key ) )
        {
            return new( group, StructureNames.ShowStatusBar, true );
        }

        if ( section == SettingsCatalogNames.Capture && key != StructureNames.Enabled )
        {
            return new( group, StructureNames.Enabled );
        }

        if ( IsToolbarChild( section, key ) )
        {
            return new( group, StructureNames.Enabled );
        }

        return new( group );
    }

    private static bool IsToolbarChild( string section, string key ) => section == SettingsCatalogNames.Toolbar &&
        key is not (StructureNames.Enabled or StructureNames.ToolPreview or PresetNoticeNames.Key);

    private static string GroupOf( string section, string key )
    {
        if ( Groups.TryGetValue( section + ConfiguratorFieldNames.Separator + key, out var group ) )
        {
            return group;
        }

        if ( ConfiguratorSettings.IsMonitorsCard( section, key ) )
        {
            return StructureNames.Monitors;
        }

        if ( IsZoomSetting( section, key ) || section == TokenNames.Overlay && key == ZoomPillNames.ShowKey )
        {
            return StructureNames.Zoom;
        }

        if ( IsPresenterSetting( section, key ) )
        {
            return StructureNames.Presenter;
        }

        if ( IsStatusLook( section, key ) )
        {
            return StructureNames.StatusLook;
        }

        if ( IsStatusSetting( section, key ) || key.StartsWith( StructureNames.StatusPrefix, StringComparison.Ordinal ) )
        {
            return StructureNames.Status;
        }

        if ( IsHelpSetting( section, key ) )
        {
            return StructureNames.Help;
        }

        if ( key.StartsWith( StructureNames.SpotlightPrefix, StringComparison.Ordinal ) )
        {
            return StructureNames.Spotlight;
        }

        if ( key.StartsWith( StructureNames.LaserPrefix, StringComparison.Ordinal ) )
        {
            return StructureNames.Laser;
        }

        return section switch
        {
            SettingsCatalogNames.Drawing => StructureNames.Ink,
            SettingsCatalogNames.Tablet => StructureNames.Tablet,
            SettingsCatalogNames.Toolbar => StructureNames.Appearance,
            SettingsCatalogNames.Capture => StructureNames.Delivery,
            SettingsCatalogNames.Pdf => StructureNames.Paper,
            SettingsCatalogNames.Performance or SettingsCatalogNames.Logging => StructureNames.Advanced,
            _ => StructureNames.General
        };
    }

    // This table defines row placement; unlisted extension keys use their section's general card.
    private static readonly Dictionary<string, string> Groups = new( StringComparer.Ordinal )
    {
        [SettingsCatalogNames.OverlayDefaultMode] = StructureNames.Opening,
        [SettingsCatalogNames.OverlayPreferredOutput] = StructureNames.Monitors,
        [SettingsCatalogNames.OverlayMultiMonitor] = StructureNames.Advanced,
        [SettingsCatalogNames.OverlayUseSeveralMonitors] = StructureNames.Monitors,
        [SettingsCatalogNames.OverlayPagePerMonitor] = StructureNames.Monitors,
        [SettingsCatalogNames.OverlayColorProfile] = StructureNames.Opening,
        [SettingsCatalogNames.OverlayShowStatusBar] = StructureNames.Status,
        [FrozenBadgeNames.Path] = StructureNames.Badges,
        [SettingsCatalogNames.OverlayShowFloatingBadge] = StructureNames.Badges,
        [SettingsCatalogNames.OverlayFloatingBadgeAlways] = StructureNames.Badges,
        [SettingsCatalogNames.OverlayFloatingBadgePosition] = StructureNames.Badges,
        [SettingsCatalogNames.OverlayShowZoomPill] = StructureNames.Zoom,
        [SettingsCatalogNames.OverlayShowActiveOutput] = StructureNames.Badges,
        [SettingsCatalogNames.OverlayShowActiveOutputAlways] = StructureNames.Badges,
        [SettingsCatalogNames.OverlayAnimatePalette] = StructureNames.Menus,
        [SettingsCatalogNames.OverlayPaletteLanding] = StructureNames.Menus,
        [SettingsCatalogNames.OverlayPaletteScale] = StructureNames.Menus,
        [SettingsCatalogNames.OverlayPaletteRows] = StructureNames.Menus,
        [SettingsCatalogNames.OverlayPaletteNoticeMs] = StructureNames.Menus,
        [MessageLimits.NoticePath] = StructureNames.Messages,
        [MessageLimits.ToastPath] = StructureNames.Messages,
        [MessageLimits.PausePath] = StructureNames.Messages,
        [MessageLimits.PositionPath] = StructureNames.Messages,
        [MessageLimits.LaterPath] = StructureNames.Messages,
        [SettingsCatalogNames.OverlayContextMenu] = StructureNames.Menus,
        [HoldHintSettingNames.Path] = StructureNames.Menus,
        [SettingsCatalogNames.OverlayOnboardingHints] = StructureNames.Advanced,
        [SettingsCatalogNames.OverlayControlsDodge] = StructureNames.Advanced,
        [SettingsCatalogNames.OverlayCopyFlash] = StructureNames.Advanced,
        [SettingsCatalogNames.DrawingFontFamily] = StructureNames.Text,
        [SettingsCatalogNames.DrawingFontCycle] = StructureNames.Text,
        [SettingsCatalogNames.DrawingFontSize] = StructureNames.Text,
        [SettingsCatalogNames.DrawingFontWeight] = StructureNames.Text,
        [SettingsCatalogNames.DrawingFontItalic] = StructureNames.Text,
        [SettingsCatalogNames.DrawingTextBackground] = StructureNames.Text,
        [SettingsCatalogNames.DrawingTextHalo] = StructureNames.Text,
        [SettingsCatalogNames.DrawingTextHaloColor] = StructureNames.Text,
        [SettingsCatalogNames.Drawing + ConfiguratorFieldNames.Separator + ArrowSettingNames.HeadLength] = StructureNames.Shapes,
        [SettingsCatalogNames.Drawing + ConfiguratorFieldNames.Separator + ArrowSettingNames.HeadAngle] = StructureNames.Shapes,
        [SettingsCatalogNames.Drawing + ConfiguratorFieldNames.Separator + ArrowSettingNames.Style] = StructureNames.Shapes,
        [SettingsCatalogNames.Drawing + ConfiguratorFieldNames.Separator + ArrowSettingNames.Heads] = StructureNames.Shapes,
        [SettingsCatalogNames.DrawingFillShapes] = StructureNames.Shapes,
        [SettingsCatalogNames.DrawingPolygonSides] = StructureNames.Shapes,
        [SettingsCatalogNames.DrawingStampSize] = StructureNames.Shapes,
        [SettingsCatalogNames.DrawingSmartGuides] = StructureNames.Shapes,
        [SettingsCatalogNames.DrawingArrowsAttach] = StructureNames.Shapes,
        [SettingsCatalogNames.DrawingRedactionStyle] = StructureNames.Shapes,
        [SettingsCatalogNames.DrawingShowShapeSize] = StructureNames.Shapes,
        [SettingsCatalogNames.DrawingEraserMode] = StructureNames.Eraser,
        [SettingsCatalogNames.DrawingEraserSize] = StructureNames.Eraser,
        [SettingsCatalogNames.DrawingEraserShape] = StructureNames.Eraser,
        [SettingsCatalogNames.DrawingSmoothingPasses] = StructureNames.Recognition,
        [SettingsCatalogNames.DrawingRecognitionSensitivity] = StructureNames.Recognition,
        [SettingsCatalogNames.DrawingShapeRecognitionPaperSnap] = StructureNames.Recognition,
        [SettingsCatalogNames.DrawingShapeRecognitionFeedback] = StructureNames.Recognition,
        [SettingsCatalogNames.DrawingUndoLimit] = StructureNames.History,
        [SettingsCatalogNames.DrawingReplayStepMs] = StructureNames.History,
        [SettingsCatalogNames.DrawingCustomUndoSteps] = StructureNames.History,
        [SettingsCatalogNames.DrawingCustomRedoSteps] = StructureNames.History,
        [SettingsCatalogNames.DrawingReplayHoldFirstSeconds] = StructureNames.Replay,
        [SettingsCatalogNames.DrawingReplayHoldLastSeconds] = StructureNames.Replay,
        [SettingsCatalogNames.DrawingReplaySize] = StructureNames.Replay,
        [SettingsCatalogNames.DrawingReplayLivePage] = StructureNames.Replay,
        [SettingsCatalogNames.DrawingReplayPacing] = StructureNames.Replay,
        [SettingsCatalogNames.DrawingReplayPageTransition] = StructureNames.Replay,
        [SettingsCatalogNames.DrawingReplayAnimateStrokes] = StructureNames.Replay,
        [SettingsCatalogNames.DrawingReplayLastSteps] = StructureNames.Replay,
        [SettingsCatalogNames.DrawingReplayLastMinutes] = StructureNames.Replay,
        [DragSettingNames.HintsPath] = StructureNames.Gestures,
        [DragSettingNames.ShapeDragModifierKeysPath] = StructureNames.Gestures,
        [DragSettingNames.DrawingPrefix + DragSettingNames.DragTools] = StructureNames.Gestures,
        [DragSettingNames.DrawingPrefix + DragSettingNames.DragTool] = StructureNames.Gestures,
        [DragSettingNames.DrawingPrefix + DragSettingNames.ShiftDragTool] = StructureNames.Gestures,
        [DragSettingNames.DrawingPrefix + DragSettingNames.CtrlDragTool] = StructureNames.Gestures,
        [DragSettingNames.DrawingPrefix + DragSettingNames.CtrlShiftDragTool] = StructureNames.Gestures,
        [DragSettingNames.DrawingPrefix + DragSettingNames.TabDragTool] = StructureNames.Gestures,
        [SettingsCatalogNames.CaptureShowRegionSizeReadout] = StructureNames.Region,
        [SettingsCatalogNames.CaptureShowRegionLegend] = StructureNames.Region,
        [SettingsCatalogNames.CaptureShowRegionLoupe] = StructureNames.Region,
        [SettingsCatalogNames.CaptureRegionReview] = StructureNames.Region,
        [SettingsCatalogNames.CaptureAllowPortalFallback] = StructureNames.Advanced,
        [SettingsCatalogNames.CaptureRememberRecordingScreen] = StructureNames.Advanced,
        [SettingsCatalogNames.CaptureOcrLanguages] = StructureNames.TextRecognition,
        [SettingsCatalogNames.ToolbarHiddenItems] = StructureNames.Contents,
        [StrokeControlNames.Path] = StructureNames.Appearance,
        [SettingsCatalogNames.ToolbarItemOrder] = StructureNames.Contents,
        [SettingsCatalogNames.ToolbarPositionX] = StructureNames.Position,
        [SettingsCatalogNames.ToolbarPositionY] = StructureNames.Position,
        [SettingsCatalogNames.ToolbarPinned] = StructureNames.Position,
        [SettingsCatalogNames.ToolbarRememberState] = StructureNames.Position,
        [SettingsCatalogNames.ToolbarShowAtStart] = StructureNames.Position,
        [SettingsCatalogNames.PdfLabels] = StructureNames.Labels,
        [SettingsCatalogNames.PdfLabelPosition] = StructureNames.Labels,
        [SettingsCatalogNames.PdfLabelContent] = StructureNames.Labels,
        [SettingsCatalogNames.PdfLabelTemplate] = StructureNames.Labels,
        [SettingsCatalogNames.PdfLabelFontSize] = StructureNames.Labels,
        [SettingsCatalogNames.PdfLabelMargin] = StructureNames.Labels,
        [SettingsCatalogNames.DaemonActivationSignal] = StructureNames.Advanced,
        [SettingsCatalogNames.DaemonActivationDebounceMs] = StructureNames.Advanced,
        [SettingsCatalogNames.DaemonUpdateFeedUrl] = StructureNames.Advanced,
        [SettingsCatalogNames.SessionSave] = StructureNames.Saving,
        [SettingsCatalogNames.SessionAutosaveSeconds] = StructureNames.Saving,
        [SettingsCatalogNames.SessionAutosaveIdleMs] = StructureNames.Saving,
        [SettingsCatalogNames.SessionAutosaveFailureBackoffMs] = StructureNames.Saving,
        [SettingsCatalogNames.SessionPersistHistory] = StructureNames.Saving,
        [SessionLimitNames.UndoPath] = StructureNames.Saving,
        [SessionLimitNames.ShapesPath] = StructureNames.Restoring,
        [SettingsCatalogNames.SessionRestoreOnStart] = StructureNames.Restoring,
        [SettingsCatalogNames.SessionRestoreToolState] = StructureNames.Restoring,
        [SettingsCatalogNames.SessionPath] = StructureNames.Restoring,
        [SettingsCatalogNames.SessionBackupRetention] = StructureNames.SessionFiles,
        [SettingsCatalogNames.SessionCompress] = StructureNames.SessionFiles,
        [SettingsCatalogNames.SessionAutoCompressThresholdKb] = StructureNames.SessionFiles,
        [SettingsCatalogNames.SessionMaxFileSizeMb] = StructureNames.SessionFiles,
        [SettingsCatalogNames.DaemonUpdateCheck] = StructureNames.Updates,
        [SettingsCatalogNames.DaemonUpdateNotify] = StructureNames.Updates,
        [SettingsCatalogNames.DaemonUpdateCheckHours] = StructureNames.Updates,
        [SettingsCatalogNames.DaemonUpdateIncludePreReleases] = StructureNames.Updates
    };

    private static readonly Dictionary<string, string> Prerequisites = new( StringComparer.Ordinal )
    {
        [SettingsCatalogNames.OverlayFloatingBadgeAlways] = StructureNames.ShowFloatingBadge,
        [SettingsCatalogNames.OverlayFloatingBadgePosition] = StructureNames.ShowFloatingBadge,
        [SettingsCatalogNames.OverlayShowActiveOutputAlways] = StructureNames.ShowActiveOutput,
        [SettingsCatalogNames.DrawingTextHaloColor] = StructureNames.TextHalo,
        [SettingsCatalogNames.PdfLabelPosition] = StructureNames.PdfLabels,
        [SettingsCatalogNames.PdfLabelContent] = StructureNames.PdfLabels,
        [SettingsCatalogNames.PdfLabelTemplate] = StructureNames.PdfLabels,
        [SettingsCatalogNames.PdfLabelFontSize] = StructureNames.PdfLabels,
        [SettingsCatalogNames.PdfLabelMargin] = StructureNames.PdfLabels,
        [SettingsCatalogNames.DaemonUpdateNotify] = StructureNames.UpdateCheck,
        [SettingsCatalogNames.DaemonUpdateCheckHours] = StructureNames.UpdateCheck,
        [SettingsCatalogNames.DaemonUpdateFeedUrl] = StructureNames.UpdateCheck,
        [SettingsCatalogNames.DaemonUpdateIncludePreReleases] = StructureNames.UpdateCheck,
        [SettingsCatalogNames.DaemonActivationSignal] = StructureNames.Enabled,
        [SettingsCatalogNames.DaemonTray] = StructureNames.Enabled,
        [SettingsCatalogNames.DaemonActivationDebounceMs] = StructureNames.Enabled,
        [SettingsCatalogNames.SessionAutosaveSeconds] = StructureNames.Save,
        [SettingsCatalogNames.SessionAutosaveIdleMs] = StructureNames.Save,
        [SettingsCatalogNames.SessionAutosaveFailureBackoffMs] = StructureNames.Save,
        [TouchNames.TwoFingerTapUndoPath] = TouchNames.Gestures,
        [TouchNames.ThreeFingerTapRedoPath] = TouchNames.Gestures,
        [SettingsCatalogNames.TabletPressure] = StructureNames.Enabled,
        [SettingsCatalogNames.TabletMinimumWidth] = StructureNames.Pressure,
        [SettingsCatalogNames.TabletAutoEraser] = StructureNames.Enabled,
        [SettingsCatalogNames.BoardsShowPanBadge] = StructureNames.PanEnabled
    };

    /// <summary>The rows that apply only while a choice holds one value: PDF export's custom size and its custom label template.</summary>
    private static readonly Dictionary<string, ChoicePrerequisite> ChoicePrerequisites = new( StringComparer.Ordinal )
    {
        [SettingsCatalogNames.PdfCustomWidth] = new( StructureNames.PdfPageSize, nameof( PdfPageSize.Custom ) ),
        [SettingsCatalogNames.PdfCustomHeight] = new( StructureNames.PdfPageSize, nameof( PdfPageSize.Custom ) ),
        [SettingsCatalogNames.PdfLabelTemplate] = new( StructureNames.PdfLabelContent, nameof( PdfLabelContent.CustomTemplate ) )
    };

    private static readonly HashSet<string> RuntimeParents = new( StringComparer.Ordinal )
    {
        SettingsCatalogNames.OverlayShowActiveOutput, SettingsCatalogNames.OverlayShowFloatingBadge, SettingsCatalogNames.DrawingTextHalo
    };
}
