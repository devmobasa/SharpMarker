using SharpMarker.Config;
using SharpMarker.Domain;

namespace SharpMarker.TestSupport;

/// <summary>The Phase 5b chrome/font fixture keeps its assigned-area scope; integration probes use UiText.SimplifiedChinese.</summary>
internal static class ChineseChromeFixture
{
    internal static UiText Text { get; } = UiText.English with
    {
        Language = UiLanguageNames.SimplifiedChinese,
        Panels = PanelText.SimplifiedChinese,
        ToolbarStyles = ToolbarStylesText.SimplifiedChinese,
        Properties = PropertiesText.SimplifiedChinese,
        Popup = PopupText.SimplifiedChinese,
        Domain = new SimplifiedChineseCaptionsText( ),
        Status = StatusText.SimplifiedChinese,
        Capture = CaptureText.SimplifiedChinese,
        Boards = BoardsText.SimplifiedChinese,
        Shortcuts = ShortcutsText.SimplifiedChinese,
        Menus = MenuText.SimplifiedChinese,
        BoardEditor = BoardEditorText.SimplifiedChinese,
        Toolbar = ToolbarText.SimplifiedChinese,
        FontPicker = FontPickerText.SimplifiedChinese,
        CommandPanel = CommandPanelText.SimplifiedChinese,
        Canvas = CanvasText.SimplifiedChinese,
        Radial = new SimplifiedChineseRadialText( ),
        Picker = PickerText.SimplifiedChinese,
        PenFeel = PenFeelText.SimplifiedChinese,
        Paint = PaintText.SimplifiedChinese,
        Hud = new SimplifiedChineseHudText( ),
        Tour = TourText.SimplifiedChinese,
        Labels = new SimplifiedChineseLabelText( ),
        Zoom = ZoomText.SimplifiedChinese,
        Passthrough = PassthroughText.SimplifiedChinese,
        ContextMenu = ContextMenuText.SimplifiedChinese,
        Drag = DragText.SimplifiedChinese,
        Ruler = RulerText.SimplifiedChinese,
        Prompt = PromptText.SimplifiedChinese,
        Eyedropper = EyedropperText.SimplifiedChinese
    };

    internal static byte[] Font( ) => File.ReadAllBytes( Path.Combine( AppContext.BaseDirectory,
        "Fixtures", "InterfaceLanguages", "NotoSansCJKsc-Catalogue.otf" ) );
}
