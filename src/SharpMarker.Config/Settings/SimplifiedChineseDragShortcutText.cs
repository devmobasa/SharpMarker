namespace SharpMarker.Config;

public sealed class SimplifiedChineseDragShortcutText : DragShortcutText
{
    public override string None => "无";

    public override string DragWith => "拖动快捷键";

    public override string ApplyDrag => "应用拖动快捷键";

    public override string ChooseDragHint => "Tab：选择拖动 · 方向键：更改 · Enter：应用 · Esc：取消";

    public override string EditDrags => "在绘图中编辑";

    public override string SuggestKeys => "为形状工具建议快捷键";

    public override string SuggestHelp => "预览未绑定形状工具的可用按键。应用后更改草稿；放弃可撤销更改。";

    public override string SuggestKeywords => "建议 分配 形状 工具 直线 箭头 矩形 椭圆 多边形 按键 快捷键";

    public override string HintKeywords => "拖动 快捷键 指针 光标 提示 预览";

    public override string ShapeDragHint => "绘制形状时，启用该设置后，Ctrl/Shift 颜色键和 +/- 替代默认快捷键。自行绑定的组合键始终保留其命令。";

    public override string ApplyKeys => "应用建议快捷键";

    public override string Cancel => "取消";

    public override string Gesture( DragShortcutBinding binding )
    {
        var modifier = Modifier( binding.Modifier );
        var button = binding.Button switch
        {
            DragSettingNames.Right => "右键拖动",
            DragSettingNames.Middle => "中键拖动",
            _ => "拖动"
        };

        return modifier.Length == 0 ? button : modifier + " + " + button;
    }

    public override string DrawsOne( string keys, string drags ) => keys.Length == 0 ? $"当前：无按键 · {drags}绘制一个" : $"另有：{drags}绘制一个";

    public override string EditToolDrags( string tool ) => $"在绘图中编辑 · {tool}";

    public override string Assigned( string gesture, string tool, string? displaced )
    {
        var assigned = $"{gesture}：{tool}";
        if ( displaced is not null )
        {
            assigned += $" · 替换{displaced}";
        }

        return assigned;
    }

    public override string Suggestion( string tool, string key, string? owner, bool alreadyBound )
    {
        if ( alreadyBound )
        {
            return $"{tool}：跳过（已有快捷键）";
        }

        return owner is null ? $"{tool}：分配 {key}" : $"{tool}：跳过 {key}（{owner}正在使用）";
    }
}
