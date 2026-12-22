using System.Collections.Frozen;

namespace SharpMarker.Services.Shortcuts;

public sealed class SimplifiedChineseServiceText : ServiceText
{
    public override IReadOnlyDictionary<string, string> Shortcuts { get; } = new Dictionary<string, string>( StringComparer.Ordinal )
    {
        [SharpMarker.Config.ToggleShortcut.Id] = "显示或隐藏叠层",
        [ProtocolNames.TogglePassthrough] = "开启或关闭穿透",
        [ProtocolNames.DrawHold] = "穿透时按住绘制",
        [ProtocolNames.DrawToggle] = "穿透时轻按切换绘制，按住临时绘制",
        [ProtocolNames.DrawStroke] = "穿透时绘制一笔"
    }.ToFrozenDictionary( StringComparer.Ordinal );

    public override string PortalBindingSetup => "需要桌面条目。运行 wayscriber --install-desktop-entry，然后重启后台服务。";

    public override string PortalTakesNoName => "无法将应用名称告知此桌面门户，这可能就是原因。";

    public override string TapOrHoldBinding => "轻按可开启或关闭绘制。按住可绘制，松开即停止。";

    public override string ClassicHoldBinding => """
        按住可绘制，松开即停止。轻按切换绘制需要 Lua 配置。也可以另设快捷键绘制一笔。
        如果在锁屏时松开，Wayscriber 收不到松开操作。解锁后如果仍在绘制，请按 Escape 停止。
        """;

    public override string OptionalDrawingBindings => "也可以分别绑定按住绘制和绘制一笔。";

    public override string GuardedChordInstructions => """
        如果没有 Scroll Lock 键，请用以下组合键替换上面的 Scroll Lock 配置。
        按住时可以改变修饰键，应用仍可收到松开操作。
        如果 Hyprland 的 Super+Alt+H 绑定没有收到松开操作，下一次按组合键只会重置绑定。再按一次即可绘制。重新加载 Hyprland 配置也可以重置绑定。
        """;

    public override string GuardedChordLuaOnly => "没有 Scroll Lock 键时，请使用 Lua 示例中的组合键。运行 wayscriber --print-binds hyprland-lua。";

    public override Images.FileChooserText FileChoosers { get; } = new Images.SimplifiedChineseFileChooserText( );

    public override string StartupFailureTitle => "Wayscriber 无法启动";
}
