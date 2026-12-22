using System.Collections.Frozen;
using SharpMarker.Domain;

namespace SharpMarker.Configurator;

public sealed partial class SimplifiedChineseControlsText : ControlsText
{
    internal override SharpMarker.Domain.ColorCaptionsText QuickColors { get; } = new SharpMarker.Domain.SimplifiedChineseColorCaptionsText( );

    public override string Cut => "剪切";

    public override string Copy => "复制";

    public override string Paste => "粘贴";

    public override string Cancel => "取消";

    public override string Reset => "重置";

    public override string Modified => "已修改";

    public override string Empty => "空";

    public override string On => "开";

    public override string Off => "关";

    public override string None => "无";

    public override string Choose => "选择…";

    public override string Browse => "浏览…";

    public override string NoFileDialog => "此桌面没有文件对话框。请直接输入路径。";

    public override string DrawingColors => "绘图颜色";

    public override string Hex => "十六进制";

    public override string HexPlaceholder => "#rrggbb";

    public override string ColorProblem => "使用 #rrggbb 或 #rrggbbaa。";

    public override string EmptyColorHelp => "选择无可将设置留空。";

    public override string Lightness => "亮度";

    public override string Chroma => "色度";

    public override string Hue => "色相";

    public override string HueAndChroma => "色相和色度";

    public override string FontUnavailable => "此设备上没有该字体；将使用回退字体。";

    public override string FontCatalogUnavailable => "无法加载已安装的字体；输入的名称已保留。";

    public override string MoveUp => "上移";

    public override string MoveDown => "下移";

    public override string Remove => "移除";

    public override string ScrollLineUp => "向上滚动一行";

    public override string ScrollLineDown => "向下滚动一行";

    public override string ScrollPageUp => "向上滚动一页";

    public override string ScrollPageDown => "向下滚动一页";

    public override string ScrollPosition => "位置";

    public override IReadOnlyDictionary<string, string> Colors { get; } = new Dictionary<string, string>( StringComparer.Ordinal )
    {
        ["red"] = "红色",
        ["green"] = "绿色",
        ["blue"] = "蓝色",
        ["yellow"] = "黄色",
        ["orange"] = "橙色",
        ["pink"] = "粉色",
        ["purple"] = "紫色",
        ["cyan"] = "青色",
        ["white"] = "白色",
        ["black"] = "黑色"
    }.ToFrozenDictionary( StringComparer.Ordinal );

    public override string ResetQuestion( int count ) => FormattableString.Invariant( $"重置 {count} 项设置？" );

    public override string ResetSetting( string label ) => $"将 {label} 重置为默认值";

    public override string DefaultValue( string value ) => $"重置为默认值：{value}";

    public override string BrowseFor( string label ) => $"浏览 {label}";

    public override string ColorAsHex( string label ) => $"{label} 的十六进制值";

    public override string NoColor( string label ) => $"无 {label}";

    public override string MoveItem( string label, bool up ) => up ? $"上移 {label}" : $"下移 {label}";

    public override string RemoveItem( string label ) => $"移除 {label}";

    public override string List( IEnumerable<string> items ) => string.Join( "、", items );

    public override string Named( string label, string detail ) => string.IsNullOrWhiteSpace( detail ) ? label : $"{label}，{detail}";

    public override string Chosen( string label ) => $"{label}，已选择";

    public override string NumberWithUnit( string value, string? unit ) => unit is null ? value : $"{value} {unit}";

    public override string LightnessValue( double lightness ) => FormattableString.Invariant( $"{OklchReadouts.Percent( lightness )}%" );

    public override string ChromaValue( double chroma ) => FormattableString.Invariant( $"{chroma:0.000}" );

    public override string HueValue( double hue ) => FormattableString.Invariant( $"{OklchReadouts.Degrees( hue )}°" );
}
