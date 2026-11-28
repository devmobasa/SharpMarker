using System.Collections.Immutable;

namespace SharpMarker.Config;

public static partial class CommandSpecifications
{
    private static ImmutableArray<CommandSpecification> PaletteCommands( ) =>
    [
        PaletteCommand( PaletteCommandNames.Board, "Go to board ›", "board number name 画板 名称 编号" ),
        PaletteCommand( PaletteCommandNames.Stamp, "Stamp ›", "stamp glyph review check cross 印章 图案" ),
        PaletteCommand( PaletteCommandNames.Colour, "Colour ›", "color colour hex quick palette 颜色 快捷 调色板" ),
        PaletteCommand( PaletteCommandNames.TextWeight, "Text weight ›", "text font weight bold 字重 粗体" ),
        PaletteCommand( PaletteCommandNames.Font, "Font ›", "font family text 字体 文字" ),
        PaletteCommand( PaletteCommandNames.Template, "New board from template ›", "new board template gallery 新建 画板 模板" ),
        PaletteCommand( PaletteCommandNames.Session, "Open session ›", "open recent named session 打开 最近 会话" ),
        PaletteCommand( PaletteCommandNames.Page, "Go to page ›", "page scene slide number name 页面 页 场景" ),
        PaletteCommand( PaletteCommandNames.Preset, "Apply preset ›", "preset slot style 预设 槽位 样式" ),
        PaletteCommand( PaletteCommandNames.Profile, "Colour profile ›", "color colour profile print contrast 颜色 配置 打印 对比度" ),
        PaletteCommand( PaletteCommandNames.Theme, "Interface theme ›", "ui theme light dark auto 界面 主题 浅色 深色 自动" ),
        PaletteCommand( PaletteCommandNames.Layout, "Toolbar layout ›", "toolbar layout simple regular advanced 工具栏 布局" ),
        PaletteCommand( PaletteCommandNames.ZoomPosition, "Zoom pill position ›", "zoom pill corner position 缩放 位置" ),
        PaletteCommand( PaletteCommandNames.StatusPosition, "Status bar position ›", "status bar corner position 状态栏 位置" ),
        PaletteCommand( PaletteCommandNames.HudPosition, "Input HUD position ›", "input hud keys position 输入 提示 位置" ),
        PaletteCommand( PaletteCommandNames.LandingStyle, "Palette landing ›", "palette landing animation rocket engine legs 命令 面板 降落 动画 火箭" ),
        PaletteCommand( PaletteCommandNames.MultiMonitor, "Disable monitor switching",
            "monitor multi several page screens displays across all 多 显示器 屏幕 页面" ) with
        {
            Toggle = new( "Allow switching monitors", "Disable monitor switching" )
        },
        PaletteCommand( PaletteCommandNames.UseSeveralMonitors, "Drawing area ›",
            "drawing area one single monitor multi several page screens displays across all 多 显示器 屏幕 页面 绘图 范围" ),
        PaletteCommand( PaletteCommandNames.PagePerMonitor, "Choose pages separately on each monitor",
            "monitor multi several page screens displays across all 多 显示器 屏幕 页面" ) with
        {
            Toggle = new( "Choose pages separately on each monitor", "Share one canvas across monitors" )
        },
        PaletteCommand( PaletteCommandNames.Motion, "Reduce motion", "ui reduced motion animation 动画 减少 动效" ) with
        {
            Toggle = new( "Reduce motion", "Allow motion" )
        },
        PaletteCommand( PaletteCommandNames.Landing, "Turn off palette landing", "palette landing animation 命令 面板 降落 动画" ) with
        {
            Toggle = new( "Turn on palette landing", "Turn off palette landing" )
        },
        PaletteCommand( PaletteCommandNames.Notices, "Turn off palette notices", "palette notices notification 命令 面板 通知 提示" ) with
        {
            Toggle = new( "Turn on palette notices", "Turn off palette notices" )
        }
    ];

    private static CommandSpecification PaletteCommand( string name, string label, string keywords ) =>
        new( new( PaletteCommandNames.Id( name ) ), name, label, CommandGroups.App, keywords, [], CommandVisibility.Palette ) { AllowDuringTextInput = true };
}
