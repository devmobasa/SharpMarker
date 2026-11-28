using SharpMarker.Config;

namespace SharpMarker.Interaction.Menus;

internal sealed partial class PaletteSource
{
    /// <summary>The setting a row offers to show in Settings, for a command or a palette step; none for the rest.</summary>
    internal static ConfiguratorFieldTarget? Setting( string? command ) => command switch
    {
        CommandNames.ToggleInputHud or CommandNames.OpenInputHudSettings => ConfiguratorFieldTarget.InputHud,
        CommandNames.OpenClickHighlightSettings or CommandNames.ToggleClickHighlights => ConfiguratorFieldTarget.ClickHighlight,
        CommandNames.OpenInterfaceLanguage => ConfiguratorFieldTarget.Language,
        CommandNames.ToggleToolbar => new( LocalNames.Toolbar, LocalNames.Visible ),
        CommandNames.CycleToolbarDisplay => new( LocalNames.Toolbar, LocalNames.Display ),
        CommandNames.ToggleStatusBar => new( ConfiguratorSections.Overlay, LocalNames.ShowStatusBar ),
        CommandNames.ToggleFloatingBadge => new( ConfiguratorSections.Overlay, LocalNames.ShowFloatingBadge ),
        CommandNames.ToggleZoomChip => new( ConfiguratorSections.Overlay, LocalNames.ShowZoomPill ),
        CommandNames.TogglePresenterTimer or CommandNames.PausePresenterTimer or CommandNames.ResetPresenterTimer =>
            new( ConfiguratorSections.Overlay, LocalNames.TimerMinutes ),
        CommandNames.ToggleStrokeHalo => new( LocalNames.Drawing, LocalNames.StrokeHalo ),
        CommandNames.ToggleSmartGuides => new( LocalNames.Drawing, LocalNames.SmartGuides ),
        CommandNames.IncreasePenSmoothing or CommandNames.DecreasePenSmoothing => new( LocalNames.Drawing, LocalNames.SmoothingPasses ),
        CommandNames.IncreaseShapeRecognitionSensitivity or CommandNames.DecreaseShapeRecognitionSensitivity =>
            new( LocalNames.Drawing, LocalNames.RecognitionSensitivity ),
        CommandNames.EraserModeObject or CommandNames.EraserModePixel or CommandNames.ToggleEraserMode =>
            new( LocalNames.Drawing, LocalNames.EraserMode ),
        CommandNames.EraserShapeRound or CommandNames.EraserShapeRectangle => new( LocalNames.Drawing, LocalNames.EraserShape ),
        CommandNames.IncreaseFontSize or CommandNames.DecreaseFontSize or CommandNames.SetDrawingFontSize =>
            new( LocalNames.Drawing, LocalNames.FontSize ),
        CommandNames.IncreaseThickness or CommandNames.DecreaseThickness or CommandNames.SetDrawingThickness =>
            new( LocalNames.Drawing, LocalNames.DefaultThickness ),
        CommandNames.IncreaseMarkerOpacity or CommandNames.DecreaseMarkerOpacity => new( LocalNames.Drawing, LocalNames.HighlighterOpacity ),
        CommandNames.IncreaseSpotlightMagnification or CommandNames.DecreaseSpotlightMagnification =>
            new( ConfiguratorSections.Overlay, LocalNames.SpotlightMagnification ),
        PaletteCommandNames.Theme => new( UiLanguageNames.Section, LocalNames.Theme ),
        PaletteCommandNames.MultiMonitor => new( ConfiguratorSections.Overlay, LocalNames.MultiMonitor ),
        PaletteCommandNames.UseSeveralMonitors => new( ConfiguratorSections.Overlay, LocalNames.UseSeveralMonitors ),
        PaletteCommandNames.PagePerMonitor => new( ConfiguratorSections.Overlay, LocalNames.PagePerMonitor ),
        PaletteCommandNames.Motion => new( UiLanguageNames.Section, LocalNames.ReducedMotion ),
        PaletteCommandNames.Landing => new( ConfiguratorSections.Overlay, LocalNames.AnimatePalette ),
        PaletteCommandNames.LandingStyle => new( ConfiguratorSections.Overlay, LocalNames.PaletteLanding ),
        PaletteCommandNames.Notices => new( ConfiguratorSections.Overlay, PaletteNoticeLimits.Key ),
        PaletteCommandNames.Profile or CommandNames.ColorProfileNormal or CommandNames.ColorProfilePrint or CommandNames.ColorProfileHighContrast =>
            new( LocalNames.RenderProfiles, LocalNames.Active ),
        PaletteCommandNames.Layout or CommandNames.ToolbarLayoutSimple or CommandNames.ToolbarLayoutRegular or CommandNames.ToolbarLayoutAdvanced =>
            new( LocalNames.Toolbar, LocalNames.Layout ),
        PaletteCommandNames.ZoomPosition => new( ConfiguratorSections.Overlay, ZoomPillNames.PositionKey ),
        PaletteCommandNames.StatusPosition => new( ConfiguratorSections.Overlay, LocalNames.StatusBarPosition ),
        PaletteCommandNames.HudPosition or CommandNames.CycleInputHudPosition => new( ConfiguratorSections.InputHud, LocalNames.Position ),
        PaletteCommandNames.Font or CommandNames.OpenFontPicker or CommandNames.SetFontFamily or
            CommandNames.CycleFontFamily or CommandNames.CycleFontFamilyPrevious => new( LocalNames.Drawing, LocalNames.FontFamily ),
        _ => null
    };
}

file static class LocalNames
{
    internal const string MultiMonitor = "multiMonitor";

    internal const string UseSeveralMonitors = "useSeveralMonitors";

    internal const string PagePerMonitor = "pagePerMonitor";

    internal const string ShowStatusBar = "showStatusBar";

    internal const string ShowFloatingBadge = "showFloatingBadge";

    internal const string ShowZoomPill = "showZoomPill";

    internal const string TimerMinutes = "timerMinutes";

    internal const string SmartGuides = "smartGuides";

    internal const string StrokeHalo = "strokeHalo";

    internal const string SmoothingPasses = "smoothingPasses";

    internal const string RecognitionSensitivity = "recognitionSensitivity";

    internal const string Theme = "theme";

    internal const string ReducedMotion = "reducedMotion";

    internal const string AnimatePalette = "animatePalette";

    internal const string PaletteLanding = "paletteLanding";

    internal const string RenderProfiles = "renderProfiles";

    internal const string Active = "active";

    internal const string Toolbar = "toolbar";

    internal const string Layout = "layout";

    internal const string StatusBarPosition = "statusBarPosition";

    internal const string Position = "position";

    internal const string Drawing = "drawing";

    internal const string FontFamily = "fontFamily";

    internal const string Visible = "visible";

    internal const string Display = "display";

    internal const string EraserMode = "eraserMode";

    internal const string EraserShape = "eraserShape";

    internal const string FontSize = "fontSize";

    internal const string DefaultThickness = "defaultThickness";

    internal const string HighlighterOpacity = "highlighterOpacity";

    internal const string SpotlightMagnification = "spotlightMagnification";
}
