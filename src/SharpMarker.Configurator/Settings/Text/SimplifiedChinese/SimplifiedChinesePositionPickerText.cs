namespace SharpMarker.Configurator;

public sealed class SimplifiedChinesePositionPickerText : PositionPickerText
{
    public override string Toolbar => "工具栏";

    public override string ZoomPill => "缩放标签片";

    public override string StatusBar => "状态栏";

    public override string InputHud => "输入提示";

    public override string Badge => "标记";

    public override string AsideForToolbar => "会避开工具栏。";

    public override string AsideForZoomPill => "会避开缩放标签片。";

    public override string AsideForStatusBar => "会避开状态栏。";

    public override string AsideForInputHud => "会避开输入提示。";

    public override string Preview => "位置预览";

    public override string PreviewHelp => "拖动工具栏来移动；上方的滑块可设置精确数值。";
}
