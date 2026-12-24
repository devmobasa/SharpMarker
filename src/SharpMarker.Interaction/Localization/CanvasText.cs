using System.Globalization;

namespace SharpMarker.Interaction.Localization;

/// <summary>Hints and messages shown while drawing, cropping and typing on the canvas.</summary>
public sealed partial class CanvasText
{
    public required string DesktopCaptureDisabledUseSecure { get; init; }

    public required string FinishCroppingWithEnterOrCancelWithEscape { get; init; }

    public required string EditNotCommittedPageUnchanged { get; init; }

    public required string Callout { get; init; }

    public required string WindowTooSmallForTheMenu { get; init; }

    public required string ContextMenuOff { get; init; }

    public required string PolygonHint { get; init; }

    public required string CropHint { get; init; }

    public required string InvalidPolygon { get; init; }

    public required string Circle { get; init; }

    public required string Ellipse { get; init; }

    public required string Line { get; init; }

    public required string Rectangle { get; init; }

    public required string Triangle { get; init; }

    public required string RecognizedWithKeyFormat { get; init; }

    public required string RecognizedUndoFormat { get; init; }

    public string Recognized( string name, string key ) =>
        string.Format( CultureInfo.InvariantCulture, key.Length > 0 ? RecognizedWithKeyFormat : RecognizedUndoFormat, name, key );

    public static CanvasText English { get; } = new( )
    {
        Circle = "Circle",
        Ellipse = "Ellipse",
        Line = "Line",
        Rectangle = "Rectangle",
        Triangle = "Triangle",
        RecognizedWithKeyFormat = "{0} · {1} keeps ink",
        RecognizedUndoFormat = "{0} · Undo keeps ink",
        CropHint = "Crop · Enter applies · Esc cancels",
        InvalidPolygon = "A polygon needs three distinct points that are not on one line.",
        DesktopCaptureDisabledUseSecure = "Desktop capture is disabled; use Secure, Black out or a board background",
        FinishCroppingWithEnterOrCancelWithEscape = "Finish cropping with Enter or cancel with Escape",
        EditNotCommittedPageUnchanged = "The edit could not be committed; the saved page is unchanged.",
        Callout = "Callout",
        WindowTooSmallForTheMenu = "Window too small for the menu",
        ContextMenuOff = "The context menu is off in Settings",
        PolygonHint = "Click points · Enter or double-click finishes · Backspace removes · Esc cancels"
    };

    public static CanvasText SimplifiedChinese { get; } = new( )
    {
        Circle = "圆",
        Ellipse = "椭圆",
        Line = "直线",
        Rectangle = "矩形",
        Triangle = "三角形",
        RecognizedWithKeyFormat = "{0} · {1} 保留笔迹",
        RecognizedUndoFormat = "{0} · 撤销保留笔迹",
        CropHint = "裁剪 · Enter 应用 · Esc 取消",
        InvalidPolygon = "多边形至少需要 3 个不共线的不同点。",
        DesktopCaptureDisabledUseSecure = "桌面截图已禁用；请使用安全遮盖、涂黑或画板背景",
        FinishCroppingWithEnterOrCancelWithEscape = "按 Enter 完成裁剪，或按 Escape 取消",
        EditNotCommittedPageUnchanged = "无法提交编辑；已保存页面未更改。",
        Callout = "步骤标记",
        WindowTooSmallForTheMenu = "窗口过小，无法显示菜单",
        ContextMenuOff = "右键菜单已在设置中关闭",
        PolygonHint = "点击添加点 · Enter 或双击完成 · Backspace 移除 · Esc 取消"
    };
}
