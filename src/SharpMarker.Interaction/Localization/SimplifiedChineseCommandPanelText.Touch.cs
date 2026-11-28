namespace SharpMarker.Interaction.Localization;

public sealed partial class SimplifiedChineseCommandPanelText : CommandPanelText
{
    private static readonly Dictionary<TouchHelpKey, string> TouchCaptions = new( )
    {
        [TouchHelpKey.TouchpadPinch] = "触控板捏合",
        [TouchHelpKey.LongPress] = "长按",
        [TouchHelpKey.OpenMenu] = "打开菜单",
        [TouchHelpKey.Title] = "触摸",
        [TouchHelpKey.OneFinger] = "单指",
        [TouchHelpKey.DrawAndButtons] = "绘图和轻点按钮",
        [TouchHelpKey.MoveAndButtons] = "移动视图和轻点按钮",
        [TouchHelpKey.ButtonsOnly] = "轻点按钮",
        [TouchHelpKey.Pinch] = "双指捏合",
        [TouchHelpKey.Zoom] = "缩放",
        [TouchHelpKey.TwoFingerDrag] = "双指拖动",
        [TouchHelpKey.MoveViewOrBoard] = "移动视图；在画板上移动画板",
        [TouchHelpKey.TwoFingerTap] = "双指轻点",
        [TouchHelpKey.ThreeFingerTap] = "三指轻点",
        [TouchHelpKey.EnableGestures] = "在设置 › 绘图 › 数位板与触摸中开启双指手势，即可捏合缩放、移动和轻点。"
    };
}
