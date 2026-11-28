namespace SharpMarker.Interaction.Localization;

public sealed partial class SimplifiedChineseStatusText : StatusText
{
    public SimplifiedChineseStatusText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        HelpTooltip = transform( "所有快捷键和命令" );
        SearchEveryCommand = transform( "搜索所有命令" );
        _page = transform( "页面 {0}/{1}" );
        _pixels = transform( "{0:0} 像素" );
        _strength = transform( "强度 {0:0}" );
        _magnification = transform( "{0:0.##}×" );
        _freezeMagnification = transform( "{0:0.##}×（冻结以预览）" );
        _selectionSize = transform( "{0:0} × {1:0} 像素" );
        _selectionItems = transform( "{0} 项：{1}" );
        StickyNote = transform( "便签" );
        ColorClickToPickAnother = transform( "颜色：点击换色" );
        ToolClickToChooseAnother = transform( "工具：点击更换工具" );
        SpotlightMagnificationScrollOrToolbar = transform( "聚光灯放大倍数：在画布滚动或在工具栏调整" );
        TextSizeClickToAdjust = transform( "字号：点击调整" );
        StrengthClickToAdjust = transform( "强度：点击调整" );
        SizeClickToAdjust = transform( "大小：点击调整" );
        CurrentMonitorClickForNext = transform( "当前显示器：点击移至下一个" );
        ClickHighlights = transform( "点击高亮" );
        ClickHighlightsClickToTurnOff = transform( "点击高亮：点击关闭" );
        ShowTheToolbarAgain = transform( "重新显示工具栏" );
        AboutSharpMarker = transform( "关于 Wayscriber" );
        BoardClickToChangeIt = transform( "画板：点击更换" );
        PagesClickToSwitchOrAddOne = transform( "页面：点击切换或添加" );
        Image = transform( "图像" );
        Moved = transform( "已移动" );
        BoardMovedClickToPutBack = transform( "画板已通过 Space+drag 移动：点击复位" );
        CustomColourProfileClickForNormalColours = transform( "自定义颜色配置：点击恢复正常颜色" );
        PrintColours = transform( "打印颜色" );
        PrintProfileSelectedClickForNormalColours = transform( "已选打印配置：点击恢复正常颜色" );
        HighContrast = transform( "高对比度" );
        HighContrastSelectedClickForNormalColours = transform( "已选高对比度：点击恢复正常颜色" );
    }

    public override string StickyNote { get; }

    public override string ColorClickToPickAnother { get; }

    public override string ToolClickToChooseAnother { get; }

    public override string SpotlightMagnificationScrollOrToolbar { get; }

    public override string TextSizeClickToAdjust { get; }

    public override string StrengthClickToAdjust { get; }

    public override string SizeClickToAdjust { get; }

    public override string CurrentMonitorClickForNext { get; }

    public override string ClickHighlights { get; }

    public override string ClickHighlightsClickToTurnOff { get; }

    public override string ShowTheToolbarAgain { get; }

    public override string AboutSharpMarker { get; }

    public override string BoardClickToChangeIt { get; }

    public override string PagesClickToSwitchOrAddOne { get; }

    public override string Image { get; }

    public override string Moved { get; }

    public override string BoardMovedClickToPutBack { get; }

    public override string CustomColourProfileClickForNormalColours { get; }

    public override string PrintColours { get; }

    public override string PrintProfileSelectedClickForNormalColours { get; }

    public override string HighContrast { get; }

    public override string HighContrastSelectedClickForNormalColours { get; }
}
