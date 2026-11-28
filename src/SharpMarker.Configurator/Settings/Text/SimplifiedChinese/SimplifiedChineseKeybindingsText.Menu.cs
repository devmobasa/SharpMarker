namespace SharpMarker.Configurator;

public sealed partial class SimplifiedChineseKeybindingsText : KeybindingsText
{
    public override string ResetAllMenu => "重置所有快捷键…";

    public override string More => "更多快捷键操作";

    public override string CopyConfigPath => "复制配置文件路径";

    public override string CopyChangedJson => "以 JSON 复制已更改的快捷键";

    public override string CopyLuaBind => "复制 Hyprland 绑定（Lua）";

    public override string CopyConfBind => "复制 Hyprland 绑定（hyprland.conf）";

    public override string BindNeedsValue => "合成器绑定无法运行需要参数值的命令";

    public override string SuperAdded => "为第一个快捷键添加 Super，保留应用程序按键。可根据需要编辑建议的按键。";

    public override string ChangesFromDefaults( int count ) => count == 0 ? "与默认值相同" : $"{count} 个快捷键与默认值不同";
}
