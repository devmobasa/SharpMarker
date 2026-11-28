using System.Globalization;
using SharpMarker.Config;
using SharpMarker.Interaction.Menus;

namespace SharpMarker.Interaction.Localization;

public sealed partial class SimplifiedChineseCommandPanelText : CommandPanelText
{
    public override string ContinueLabel( string label ) => string.Format( CultureInfo.InvariantCulture, "{0} ›", label );

    public override string ColourLabel( string name, string hex ) => string.Format( CultureInfo.InvariantCulture, "{0} · {1}", name, hex );

    public override string SettingHint( string footer ) => string.Format( CultureInfo.InvariantCulture, "{0} · {1}", footer, ShowSetting );

    public override string Choose => "选择…";

    public override string StepKeys => "↑↓ 预览 · Enter 确认 · Backspace 返回 · Escape 关闭";

    public override string ShowSetting => "Ctrl+, 在设置中显示";

    private static readonly Dictionary<PaletteKind, string> ResultGroupCaptions = new( )
    {
        [PaletteKind.Commands] = "命令",
        [PaletteKind.Selection] = "选区",
        [PaletteKind.Boards] = "画板",
        [PaletteKind.Pages] = "页面",
        [PaletteKind.Presets] = "预设",
        [PaletteKind.Stamps] = "印章",
        [PaletteKind.Colours] = "颜色",
        [PaletteKind.Sessions] = "会话",
        [PaletteKind.TextWeights] = "字重",
        [PaletteKind.Fonts] = "字体",
        [PaletteKind.Profiles] = "颜色配置",
        [PaletteKind.Templates] = "画板模板",
        [PaletteKind.Layouts] = "工具栏布局",
        [PaletteKind.Themes] = "界面主题",
        [PaletteKind.ZoomPositions] = "缩放标签片位置",
        [PaletteKind.StatusPositions] = "状态栏位置",
        [PaletteKind.HudPositions] = "输入提示位置",
        [PaletteKind.Landings] = "面板降落",
        [PaletteKind.Languages] = "界面语言",
        [PaletteKind.DrawingAreas] = "绘图范围"
    };

    public override string AllResults( int count, string group ) => string.Format( CultureInfo.InvariantCulture, "全部 {0} 个{1} ›", count, group );

    public override string NewBoard( string name ) => string.Format( CultureInfo.InvariantCulture, "新建画板“{0}”", name );

    public override string NewSession( string name ) => string.Format( CultureInfo.InvariantCulture, "新建会话“{0}”", name );

    public override string UseColour( string hex ) => string.Format( CultureInfo.InvariantCulture, "使用 {0}", hex );

    public override string BoardPage( int board, int page ) => string.Format( CultureInfo.InvariantCulture, "画板 {0} · 页面 {1}", board, page );

    public override string PageOnBoard( string board, int page, int count ) =>
        string.Format( CultureInfo.InvariantCulture, "{0} · 第 {1}/{2} 页", board, page, count );

    public override string AutomaticLanguage => "自动";

    public override string ThemeName( UiTheme theme ) => theme switch
    {
        UiTheme.Light => "浅色",
        UiTheme.Dark => "深色",
        _ => "自动"
    };
}
