using SharpMarker.Config;

namespace SharpMarker.Interaction.Localization;

public sealed partial class SimplifiedChinesePopupText : PopupText
{
    private static readonly Dictionary<StatusBarItem, string> StatusItemCaptions = new( )
    {
        [StatusBarItem.ActiveOutput] = "当前输出",
        [StatusBarItem.SelectionInfo] = "选区信息",
        [StatusBarItem.Board] = "画板",
        [StatusBarItem.Page] = "页面",
        [StatusBarItem.Color] = "颜色",
        [StatusBarItem.Tool] = "工具",
        [StatusBarItem.Size] = "大小",
        [StatusBarItem.ContextIndicators] = "上下文指示",
        [StatusBarItem.ToolbarHint] = "工具栏提示",
        [StatusBarItem.Help] = "帮助",
        [StatusBarItem.About] = "关于"
    };
}
