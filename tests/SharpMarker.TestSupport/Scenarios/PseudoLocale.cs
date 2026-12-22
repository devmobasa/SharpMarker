using SharpMarker.Config;

namespace SharpMarker.TestSupport;

/// <summary>Test-only locale derived from every English area at construction; no parallel list of members is maintained.</summary>
internal static class PseudoLocale
{
    internal const string Language = "qps-ploc";

    internal static string Expand( string english ) => "[!! " + english.Replace( 'e', 'ë' ).Replace( 'a', 'å' ) + " !!]";

    internal static UiText Text { get; } = Transformed( Language, Expand );

    /// <summary>Every English area built with <paramref name="transform"/>, as the pseudo-locale and the wording tests build them.</summary>
    internal static UiText Transformed( string language, Func<string, string> transform ) =>
        new( language, new EnglishCommandText( transform ), new EnglishPanelText( transform ) )
        {
            Platform = new EnglishPlatformNoticesText( transform ),
            Configuration = new EnglishConfigurationNoticesText( transform ),
            AppNotices = new EnglishAppNoticesText( transform ),
            Workers = new EnglishWorkerNoticesText( transform ),
            Labels = new EnglishLabelText( transform ),
            Menus = new EnglishMenuText( transform ),
            Refusals = new EnglishRefusalsText( transform ),
            Canvas = new EnglishCanvasText( transform ),
            BoardEditor = new EnglishBoardEditorText( transform ),
            Boards = new EnglishBoardsText( transform ),
            CommandPanel = new EnglishCommandPanelText( transform ),
            ContextMenu = new EnglishContextMenuText( transform ),
            Properties = new EnglishPropertiesText( transform ),
            Picker = new EnglishPickerText( transform ),
            FontPicker = new EnglishFontPickerText( transform ),
            Shortcuts = new EnglishShortcutsText( transform ),
            Capture = new EnglishCaptureText( transform ),
            Tour = new EnglishTourText( transform ),
            ChromeNotices = new EnglishChromeNoticesText( transform ),
            CanvasNotices = new EnglishCanvasNoticesText( transform ),
            StyleNotices = new EnglishStyleNoticesText( transform ),
            RuntimeNotices = new EnglishRuntimeNoticesText( transform ),
            Popup = new EnglishPopupText( transform ),
            ToolbarStyles = new EnglishToolbarStylesText( transform ),
            Prompt = new EnglishPromptText( transform ),
            Passthrough = new EnglishPassthroughText( transform ),
            Sessions = new EnglishSessionsText( transform ),
            Paint = new EnglishPaintText( transform ),
            Status = new EnglishStatusText( transform ),
            TrayStatus = new EnglishTrayStatusText( transform ),
            Domain = new SharpMarker.Domain.EnglishCaptionsText( transform ),
            Zoom = new EnglishZoomText( transform ),
            Hud = new EnglishHudText( transform ),
            PenFeel = new EnglishPenFeelText( transform ),
            Feedback = new EnglishFeedbackText( transform ),
            SceneNotices = new EnglishSceneNoticesText( transform ),
            ToolbarNotices = new EnglishToolbarNoticesText( transform ),
            Toolbar = new EnglishToolbarText( transform ),
            Radial = new EnglishRadialText( transform ),
            Drag = new EnglishDragText( transform ),
            Operations = new EnglishOperationText( transform ),
            Ruler = new EnglishRulerText( transform ),
            Find = new EnglishFindText( transform ),
            Eyedropper = new EnglishEyedropperText( transform ),
            SessionActions = new EnglishSessionActionsText( transform ),
            HostNotices = new EnglishHostNoticesText( transform ),
            HostRecovery = new EnglishHostRecoveryText( transform ),
            HostFiles = new EnglishHostFilesText( transform ),
            HostProfile = new EnglishHostProfileText( transform ),
            Decisions = new EnglishDecisionText( transform )
        };
}
