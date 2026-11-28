namespace SharpMarker.Configurator;

public sealed partial class SimplifiedChineseKeybindingsText : KeybindingsText
{
    public override string HyprlandFilter => "被 Hyprland 占用";

    public override string NoneTakenByHyprland => "Hyprland 不会先占用叠层的任何快捷键。";

    public override string RefreshHyprland => "刷新 Hyprland 绑定";

    public override string RefreshHyprlandTip => "更改 Hyprland 配置后，重新读取其绑定";

    public override string HyprlandUnreadable => "无法读取 Hyprland 的绑定。";

    public override string KeepAnyway => "仍然保留";

    public override string KeepAnywayTip => "保留此快捷键；Hyprland 仍会先占用它";

    public override string HyprlandBadge( string action ) => $"Hyprland：{action}";

    public override string HyprlandTaken( string chord, string action ) => $"Hyprland 会先用 {chord} 执行“{action}”；叠层永远收不到它。";

    public override string HyprlandYours( string chord, string action ) => $"Hyprland 用 {chord} 运行 Wayscriber：{action}。这是你的绑定，不是冲突。";

    public override string HyprlandRuns( string command ) => $"Hyprland 执行：{command}";

    public override string HyprlandWarning( string chord, string action ) => $"Hyprland 将 {chord} 用于“{action}”；叠层永远收不到它。";

    public override string HyprlandFindTaken( string chord ) => $"按下 {chord} 时 Hyprland 会执行此操作；下方的叠层命令永远收不到它。";

    public override string HyprlandFindYours( string chord ) => $"按下 {chord} 时 Hyprland 会运行 Wayscriber；这是你的绑定。";
}
