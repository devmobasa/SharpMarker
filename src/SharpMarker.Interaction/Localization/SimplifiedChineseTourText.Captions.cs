using SharpMarker.Config;
using SharpMarker.Interaction.Notices;

namespace SharpMarker.Interaction.Localization;

public sealed partial class SimplifiedChineseTourText : TourText
{
    private static readonly Dictionary<TourStepId, string> TitleCaptions = new( )
    {
        [TourStepId.DrawAndUndo] = "绘制后撤销",
        [TourStepId.ColourAndSize] = "颜色和大小",
        [TourStepId.Menus] = "指针处的菜单",
        [TourStepId.FindAnything] = "查找命令",
        [TourStepId.HideAndComeBack] = "隐藏后返回"
    };

    private static readonly Dictionary<TourGoal, string> GoalCaptions = new( )
    {
        [TourGoal.Draw] = "画点什么",
        [TourGoal.Undo] = "撤销绘图",
        [TourGoal.Color] = "更改颜色",
        [TourGoal.Size] = "更改大小",
        [TourGoal.Menu] = "打开菜单",
        [TourGoal.Palette] = "打开命令面板",
        [TourGoal.Help] = "打开帮助",
        [TourGoal.Hide] = "隐藏叠层"
    };

    private static readonly Dictionary<TourStepId, string> BodyCaptions = new( )
    {
        [TourStepId.DrawAndUndo] = "随处拖动，用画笔绘制。其他工具在工具栏中。撤销可回退上一步。",
        [TourStepId.Menus] = "右键打开菜单。在对象上右键可显示对象操作。中键打开工具和颜色的径向菜单。",
        [TourStepId.FindAnything] = "命令面板按名称查找命令，帮助列出所有按键。",
        [TourStepId.HideAndComeBack] = "按 Escape 隐藏叠层，绘图保留至下次。可随时从命令面板重播导览。"
    };

    private static readonly Dictionary<DiscoveryTip, string> DiscoveryCaptions = new( )
    {
        [DiscoveryTip.Help] = "使用 {0} 查看全部快捷键。",
        [DiscoveryTip.CommandPalette] = "使用 {0} 搜索命令。",
        [DiscoveryTip.QuickAccess] = "试试快捷菜单：{0}。",
        [DiscoveryTip.StatusBar] = "点击状态栏的画板或页面部分，切换画板和页面。",
        [DiscoveryTip.CanvasPopover] = "从更多 (…) 打开画布，查看画板、页面、缩放和高级控件。",
        [DiscoveryTip.ZoomChip] = "使用缩放控件，或 {0}。",
        [DiscoveryTip.TouchGestures] = "双指捏合可缩放。",
        [DiscoveryTip.ToolbarHidden] = "使用 {0} 显示已隐藏的工具栏。"
    };
}
