using System.Collections.Frozen;

namespace SharpMarker.Services.Shortcuts;

public sealed class SimplifiedChineseServiceText : ServiceText
{
    public override IReadOnlyDictionary<string, string> Shortcuts { get; } = new Dictionary<string, string>( StringComparer.Ordinal )
    {
        [SharpMarker.Config.ToggleShortcut.Id] = "显示或隐藏叠层",
        [ProtocolNames.TogglePassthrough] = "开启或关闭穿透",
        [ProtocolNames.DrawHold] = "穿透时按住绘制",
        [ProtocolNames.DrawToggle] = "穿透时开启或关闭绘制",
        [ProtocolNames.DrawStroke] = "穿透时绘制一笔"
    }.ToFrozenDictionary( StringComparer.Ordinal );

    public override Images.FileChooserText FileChoosers { get; } = new Images.SimplifiedChineseFileChooserText( );

    public override string StartupFailureTitle => "Wayscriber 无法启动";
}
