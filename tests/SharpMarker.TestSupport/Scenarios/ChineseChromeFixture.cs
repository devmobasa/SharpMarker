using SharpMarker.Config;
using SharpMarker.Domain;

namespace SharpMarker.TestSupport;

/// <summary>The Phase 5b chrome/font fixture keeps its assigned-area scope; integration probes use UiText.SimplifiedChinese.</summary>
internal static class ChineseChromeFixture
{
    internal static UiText Text { get; } = UiText.English with
    {
        Language = UiLanguageNames.SimplifiedChinese,
        Panels = new SimplifiedChinesePanelText( ),
        ToolbarStyles = new SimplifiedChineseToolbarStylesText( ),
        Properties = new SimplifiedChinesePropertiesText( ),
        Popup = new SimplifiedChinesePopupText( ),
        Domain = new SimplifiedChineseCaptionsText( ),
        Status = new SimplifiedChineseStatusText( ),
        Capture = new SimplifiedChineseCaptureText( ),
        Boards = new SimplifiedChineseBoardsText( ),
        Shortcuts = new SimplifiedChineseShortcutsText( ),
        Menus = new SimplifiedChineseMenuText( ),
        BoardEditor = new SimplifiedChineseBoardEditorText( ),
        Toolbar = new SimplifiedChineseToolbarText( ),
        FontPicker = new SimplifiedChineseFontPickerText( ),
        CommandPanel = new SimplifiedChineseCommandPanelText( ),
        Canvas = new SimplifiedChineseCanvasText( ),
        Radial = new SimplifiedChineseRadialText( ),
        Picker = new SimplifiedChinesePickerText( ),
        PenFeel = new SimplifiedChinesePenFeelText( ),
        Paint = new SimplifiedChinesePaintText( ),
        Hud = new SimplifiedChineseHudText( ),
        Tour = new SimplifiedChineseTourText( ),
        Labels = new SimplifiedChineseLabelText( ),
        Zoom = new SimplifiedChineseZoomText( ),
        Passthrough = new SimplifiedChinesePassthroughText( ),
        ContextMenu = new SimplifiedChineseContextMenuText( ),
        Drag = new SimplifiedChineseDragText( ),
        Ruler = new SimplifiedChineseRulerText( ),
        Prompt = new SimplifiedChinesePromptText( ),
        Eyedropper = new SimplifiedChineseEyedropperText( )
    };

    internal static byte[] Font( ) => File.ReadAllBytes( Path.Combine( AppContext.BaseDirectory,
        "Fixtures", "InterfaceLanguages", "NotoSansCJKsc-Catalogue.otf" ) );
}
