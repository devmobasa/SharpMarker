namespace SharpMarker.Configurator;

public sealed partial class SimplifiedChineseKeybindingsText : KeybindingsText
{
    public override SharpMarker.Config.DragShortcutText Drags { get; } = new SharpMarker.Config.SimplifiedChineseDragShortcutText( );

    public override string ListSeparator => "、";

    public override string Title => "快捷键";

    public override string UnsupportedTitle => "不支持的绑定";

    public override string UnsupportedKnown => "此命令不能绑定按键。";

    public override string UnsupportedUnknown => "没有使用此 ID 的命令。移除后可保存不含此项的文件。";

    public override string Remove => "移除";

    public override string Search => "搜索快捷键绑定";

    public override string SearchPlaceholder => "按名称、类别或按键搜索";

    public override string NoKeyHint => "没有快捷键的命令仍可在命令面板中搜索到。";

    public override string Find => "按快捷键查找";

    public override string ClearFind => "清除快捷键筛选";

    public override string ResetShown => "重置显示项";

    public override string ResetAll => "重置所有快捷键绑定";

    public override string Reset => "重置";

    public override string Cancel => "取消";

    public override string Apply => "应用";

    public override string All => "全部";

    public override string Modified => "已修改";

    public override string Conflicts => "冲突";

    public override string Unbound => "未绑定";

    public override string Conflict => "冲突";

    public override string Invalid => "无效";

    public override string Keep => "保留在此处";

    public override string KeepTip => "在此命令上保留共用快捷键，并移除其他命令的该快捷键";

    public override string EditAsText => "以文本编辑";

    public override string NoShortcut => "无快捷键";

    public override string NoDefault => "无";

    public override string RecordingPrompt => "请按键…按 Esc 取消";

    public override string Waiting => "…";

    public override string ChipTip => "点击可录制其他快捷键。按 Delete 移除。";

    public override string TextLabel => "以文本输入快捷键，用逗号或换行分隔";

    public override string TextPlaceholder => "Ctrl+K, Alt+Escape";

    public override string Replace => "替换";

    public override string ReplaceTip => "替换其他快捷键";

    public override string CancelTip => "保留现有快捷键";

    public override string Swap => "交换";

    public override string Show => "显示";

    public override string NoModified => "尚未更改任何快捷键。";

    public override string NoConflicts => "没有快捷键绑定冲突。";

    public override string NoUnbound => "每个命令都有快捷键。";

    public override string NoBindings => "没有快捷键绑定。";

    public override string SuperRefusal => "绑定不能包含 Super";

    public override string PrimaryMouseRefusal => "左键、右键和中键用于绘图和点击；请绑定侧键";

    public override string EmptyBinding => "绑定为空。";

    public override string NoTokens => "绑定不包含任何标记。";
}
