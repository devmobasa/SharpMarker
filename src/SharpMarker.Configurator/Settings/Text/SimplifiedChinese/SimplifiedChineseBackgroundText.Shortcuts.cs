namespace SharpMarker.Configurator;

public sealed partial class SimplifiedChineseBackgroundText : BackgroundText
{
    public override string ApplyShortcut => "应用快捷键";

    public override string ReadShortcut => "读取快捷键";

    public override string ShortcutInitial => "读取此桌面已配置的快捷键。应用时也会保存当前设置。";

    public override string ShortcutInvalid =>
        "快捷键无效。可用按键：A-Z、0-9、F1-F35、space、Return、Tab、Escape、BackSpace、Delete、Insert、Home、End、Page_Up、Page_Down、" +
        "Up、Down、Left、Right、Print、Pause、plus、minus、equal、comma、period、slash、backslash、semicolon、apostrophe、grave、bracketleft、bracketright。" +
        "组合键：Ctrl、Shift、Alt、Super。留空使用默认快捷键。";

    public override string ShortcutMissing => "尚未配置快捷键。";

    public override string ShortcutUnknown => "实际快捷键未知。未收到守护进程的回复；请启动守护进程后再次读取。";

    public override string ShortcutUnassigned => "已注册，尚未分配按键。请在桌面的全局快捷键设置中为“显示或隐藏叠层”分配按键。";

    public override string ShortcutUnavailable => "守护进程没有可用的切换快捷键。请检查门户，并在桌面的全局快捷键设置中分配按键。";

    public override string PortalShortcut => "已保存首选快捷键。门户可能会要求确认，最终按键由门户决定。";

    public override string ManualShortcut => "无法自动设置。请添加合成器绑定，例如在 hyprland.conf 中添加：";

    public override string ShortcutFailed => "无法读取或应用快捷键。";

    public override string ShortcutLauncherMissing => "GNOME 需要 Wayscriber 的绝对路径。请先安装 Wayscriber，再应用快捷键。";
}
