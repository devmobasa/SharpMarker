namespace SharpMarker.Config;

public sealed partial class SimplifiedChineseCommandText : CommandText
{
    private static IEnumerable<KeyValuePair<CommandId, CommandCaption>> PaletteCaptions( )
    {
        yield return Caption( PaletteCommandNames.Board, "转到画板……", "画板 名称 编号" );
        yield return Caption( PaletteCommandNames.Stamp, "印章……", "印章 图案" );
        yield return Caption( PaletteCommandNames.Colour, "颜色……", "颜色 快捷 调色板" );
        yield return Caption( PaletteCommandNames.TextWeight, "字重……", "文本 字重 粗体" );
        yield return Caption( PaletteCommandNames.Font, "字体……", "字体 文字" );
        yield return Caption( PaletteCommandNames.Template, "从模板新建画板……", "新建 画板 模板" );
        yield return Caption( PaletteCommandNames.Session, "打开会话……", "打开 最近 会话" );
        yield return Caption( PaletteCommandNames.Page, "转到页面……", "页面 场景 页码 名称" );
        yield return Caption( PaletteCommandNames.Preset, "应用预设……", "预设 预设槽位 样式" );
        yield return Caption( PaletteCommandNames.Profile, "颜色配置……", "颜色 配置 打印 对比度" );
        yield return Caption( PaletteCommandNames.Theme, "界面主题……", "界面 主题 浅色 深色 自动" );
        yield return Caption( PaletteCommandNames.Layout, "工具栏布局……", "工具栏 布局" );
        yield return Caption( PaletteCommandNames.ZoomPosition, "缩放标签片位置……", "缩放 位置" );
        yield return Caption( PaletteCommandNames.StatusPosition, "状态栏位置……", "状态栏 位置" );
        yield return Caption( PaletteCommandNames.HudPosition, "输入提示位置……", "输入提示 位置" );
        yield return Caption( PaletteCommandNames.LandingStyle, "面板降落……", "命令 面板 降落 动画 火箭" );
        yield return Caption( PaletteCommandNames.MultiMonitor, "禁止切换显示器", "多 显示器 屏幕 页面", new( "允许切换显示器", "禁止切换显示器" ) );
        yield return Caption( PaletteCommandNames.UseSeveralMonitors, "绘图范围……", "多 显示器 屏幕 页面 绘图 范围" );
        yield return Caption( PaletteCommandNames.PagePerMonitor, "在每个显示器上分别选择页面", "多 显示器 屏幕 页面",
            new( "在每个显示器上分别选择页面", "跨显示器共用一个画布" ) );
        yield return Caption( PaletteCommandNames.Motion, "减少动效", "界面 动画 动效", new( "减少动效", "允许动效" ) );
        yield return Caption( PaletteCommandNames.Landing, "关闭面板降落", "命令 面板 降落 动画", new( "开启面板降落", "关闭面板降落" ) );
        yield return Caption( PaletteCommandNames.Notices, "关闭面板通知", "命令 面板 通知 提示", new( "开启面板通知", "关闭面板通知" ) );
    }

    private static KeyValuePair<CommandId, CommandCaption> Caption( string name, string label, string keywords, ToggleLabels? toggle = null ) =>
        new( new( PaletteCommandNames.Id( name ) ), new( label, AppCategory, keywords ) { Toggle = toggle } );
}
