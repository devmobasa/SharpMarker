using System.Collections.Frozen;
using SharpMarker.Config;
using TokenNames = SharpMarker.Interaction.Names.TokenNames;

namespace SharpMarker.Interaction.Localization;

public sealed partial class SimplifiedChinesePopupText : PopupText
{
    public override System.Collections.Immutable.ImmutableArray<(string Token, string Label)> LayoutSections { get; }

    public SimplifiedChinesePopupText( Func<string, string>? transform = null ) : base( transform, StatusItemCaptions )
    {
        transform ??= static value => value;
        _presetTitle = transform( "预设 {0}" );
        _presetEmpty = transform( "预设 {0} · 空" );
        _presetDescription = transform( "预设 {0}：{1}" );
        _presetTool = transform( "{0} · {1} · {2} 像素" );
        _emptyPresetHint = transform( "预设 {0} 为空，点击或按 {1} 保存当前工具" );
        _presetHint = transform( "{0} · {1} 应用 · {2} 保存 · {3} 清除" );
        FooterClose = transform( "↑↓ 选择 · Enter · Esc 关闭" );
        FooterEscape = transform( "Esc 关闭" );
        FooterBack = transform( "↑↓ 选择 · Enter · Esc 返回" );
        CustomizeBack = transform( "‹ 自定义工具栏" );
        _closePanel = transform( "先关闭 {0} 面板" );
        _onePage = transform( "{0} · {1} 页" );
        _manyPages = transform( "{0} · {1} 页" );
        _moveEarlier = transform( "将 {0} 向前移动" );
        _moveLater = transform( "将 {0} 向后移动" );
        _alreadyFirst = transform( "{0} 已在首位" );
        _alreadyLast = transform( "{0} 已在末位" );
        _hideEverywhere = transform( "在所有包含它的布局中隐藏 {0}" );
        _showEverywhere = transform( "在所有包含它的布局中显示 {0}" );
        _shownIn = transform( "{1} 中的 {0}：显示" );
        _hiddenIn = transform( "{1} 中的 {0}：隐藏" );
        _turnOff = transform( "在所有布局中关闭 {0}" );
        _turnOn = transform( "在所有布局中开启 {0}" );
        _onIn = transform( "{1} 中的 {0}：开" );
        _offIn = transform( "{1} 中的 {0}：关" );
        PreferencesTitle = transform( "工具栏" );
        ShownInLabel = transform( "显示于" );
        DragHint = transform( "拖动排序" );
        Layouts = new Dictionary<ToolbarLayout, string>
        {
            [ToolbarLayout.Simple] = transform( "简单" ),
            [ToolbarLayout.Regular] = transform( "常规" ),
            [ToolbarLayout.Advanced] = transform( "高级" )
        }.ToFrozenDictionary( );
        Groups = new Dictionary<string, string>
        {
            [SharpMarker.Config.ToolbarCatalog.ToolsId] = transform( "工具" ),
            [SharpMarker.Config.ToolbarCatalog.HistoryId] = transform( "历史" ),
            [SharpMarker.Config.ToolbarCatalog.WindowId] = transform( "窗口" )
        }.ToFrozenDictionary( );

        StepUndoRedo = transform( "逐步撤销/重做" );
        StepButtons = transform( "步数按钮" );
        DelaySlider = transform( "延迟滑块" );
        Pace = transform( "间隔" );
        _increaseSteps = transform( "增加{0}步数" );
        _decreaseSteps = transform( "减少{0}步数" );
        CloseMoreFirst = transform( "先关闭更多" );
        Restore = transform( "恢复" );
        ShowEveryItemInBuiltInOrder = transform( "所有布局按内置顺序显示全部项目" );
        EveryItemShownInBuiltInOrder = transform( "所有布局已按内置顺序显示全部项目" );
        MoveEarlier = transform( "向前" );
        MoveLater = transform( "向后" );
        Shapes = transform( "形状" );
        More = transform( "更多" );
        SaveSession = transform( "保存会话" );
        RestoreSessionAtStart = transform( "启动时恢复会话" );
        Simple = transform( "简单" );
        Regular = transform( "常规" );
        Advanced = transform( "高级" );
        Presets = transform( "预设" );
        QuickColors = transform( "快捷颜色" );
        History = transform( "历史" );
        Shortcuts = transform( "快捷键" );
        Icons = transform( "图标" );
        PresetNotices = transform( "预设通知" );
        CustomizeItems = transform( "自定义项目…" );
        _hiddenItems = transform( "已隐藏 {0} 项…" );
        StatusBar = transform( "状态栏…" );
        OverlayHeading = transform( "叠层" );
        InputHUD = transform( "输入提示" );
        ClickHighlights = transform( "点击高亮" );
        PinToolbar = transform( "固定工具栏" );
        DimWhenIdle = transform( "空闲时变暗" );
        RememberToolbar = transform( "记住工具栏" );
        ShowAtStart = transform( "启动时显示" );
        SaveCurrentToolHere = transform( "将当前工具保存至此" );
        SaveThisStyle = transform( "保存此样式" );
        Clear = transform( "清除" );
        Overflow = transform( "更多工具" );
        Style = transform( "样式" );
        Layout = transform( "布局" );
        Customize = transform( "自定义" );
        Palette = transform( "调色板" );
        Tools = transform( "工具" );
        Canvas = transform( "画布" );
        Session = transform( "会话" );
        Settings = transform( "设置" );
        StatusBarHeading = transform( "状态栏" );
        Interactive = transform( "可交互" );
        ClicksPassThroughWhenOff = transform( "关闭时左键点击穿透至画布。右键仍可打开这些选项。" );
        TopLeft = transform( "左上" );
        TopRight = transform( "右上" );
        BottomLeft = transform( "左下" );
        BottomRight = transform( "右下" );
        TopCenter = transform( "顶部居中" );
        BottomCenter = transform( "底部居中" );
        InputHudSettings = transform( "输入提示设置…" );
        ClickHighlightSettings = transform( "点击高亮设置…" );
        HudPosition = transform( "位置" );
        Top = transform( "顶部" );
        Bottom = transform( "底部" );
        Left = transform( "左" );
        Center = transform( "居中" );
        Right = transform( "右" );
        LayoutSections =
        [
            (TokenNames.Presets, Presets), (TokenNames.Colors, QuickColors), (TokenNames.History, History), (TokenNames.Keys, Shortcuts),
            (TokenNames.Icons, Icons)
        ];
    }

    public override string CloseMoreFirst { get; }

    public override string Restore { get; }

    public override string ShowEveryItemInBuiltInOrder { get; }

    public override string EveryItemShownInBuiltInOrder { get; }

    public override string MoveEarlier { get; }

    public override string MoveLater { get; }

    public override string Shapes { get; }

    public override string More { get; }

    public override string SaveSession { get; }

    public override string RestoreSessionAtStart { get; }

    public override string Simple { get; }

    public override string Regular { get; }

    public override string Advanced { get; }

    public override string Presets { get; }

    public override string QuickColors { get; }

    public override string History { get; }

    public override string Shortcuts { get; }

    public override string Icons { get; }

    public override string PresetNotices { get; }

    public override string CustomizeItems { get; }

    public override string StatusBar { get; }

    public override string OverlayHeading { get; }

    public override string InputHUD { get; }

    public override string ClickHighlights { get; }

    public override string PinToolbar { get; }

    public override string DimWhenIdle { get; }

    public override string RememberToolbar { get; }

    public override string ShowAtStart { get; }

    public override string SaveCurrentToolHere { get; }

    public override string SaveThisStyle { get; }

    public override string Clear { get; }

    public override string Overflow { get; }

    public override string Style { get; }

    public override string Layout { get; }

    public override string Customize { get; }

    public override string Palette { get; }

    public override string Tools { get; }

    public override string Canvas { get; }

    public override string Session { get; }

    public override string Settings { get; }

    public override string StatusBarHeading { get; }

    public override string Interactive { get; }

    public override string ClicksPassThroughWhenOff { get; }

    public override string TopLeft { get; }

    public override string TopRight { get; }

    public override string BottomLeft { get; }

    public override string BottomRight { get; }
}
