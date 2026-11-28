namespace SharpMarker.Interaction.Localization;

public sealed partial class SimplifiedChineseStyleNoticesText : StyleNoticesText
{
    public SimplifiedChineseStyleNoticesText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        ArrowStyles = BuildArrowStyles( transform );
        RedactionModes = BuildRedactionModes( transform );
        _arrowStyle = transform( "箭头样式：{0}" );
        _redactionStyle = transform( "遮盖样式：{0}" );
        _highlighterOpacity = transform( "荧光笔不透明度 {0}%" );
        _savedPreset = transform( "已保存预设 {0}：{1}" );
        _presetIsAlreadyEmpty = transform( "预设 {0} 已为空" );
        _clearedPreset = transform( "已清除预设 {0}" );
        _presetIsEmptySavesTheCurrentTool = transform( "预设 {0} 为空；按 {1} 可将当前工具保存到此处" );
        _preset = transform( "预设 {0}" );
        _presetDescription = transform( "预设 {0}：{1}" );
        _palette = transform( "调色板：{0}" );
        _drawingPreset = transform( "绘图预设：{0}" );
        _unavailableRenderingUsesAFallbackStoredText = transform( "字体“{0}”不可用；渲染使用回退字体。已存文本保留原字体族。" );
        _fontsUnavailable = transform( "字体“{0}”不可用；渲染使用回退字体。已存文本保留原字体族。" );
        _fontIsUnavailableUsingSans = transform( "字体“{0}”不可用；改用 Sans" );
        _font = transform( "字体：{0}" );
        _unavailableCycleFontsSkipped = transform( "{0} · 已跳过不可用的循环字体" );
        RestartArrowLabels = transform( "重新开始箭头编号" );
        Standard = transform( "标准" );
        Pointy = transform( "尖头" );
        Curved = transform( "弯曲" );
        End = transform( "终点" );
        Start = transform( "起点" );
        Both = transform( "两端" );
        RestartCalloutNumbers = transform( "重新开始步骤标记编号" );
        Style = transform( "样式" );
        LastPropertyEditDoesNotApply = transform( "上次属性编辑不适用于此选区。" );
        Font = transform( "字体“" );
        Fonts = transform( "字体“" );
        ChooseAFontFamilyFirst = transform( "请先选择字体族" );
        ChooseAValueFirst = transform( "请先选择一个值" );
        FontCatalogueIsLoadingTryAgainShortly = transform( "正在加载字体目录；请稍后重试" );
        NoFontsConfiguredToCycleThrough = transform( "未配置循环字体" );
        NoInstalledCycleFonts = transform( "配置的循环字体均未安装；请在字体选择器中选择字体" );
        SelectADrawingFirst = transform( "请先选择绘图" );
        PresetChangedForThisRun = transform( "预设仅在本次运行中更改；暂时无法保存样式库。" );
        FillOn = transform( "填充已开启" );
        FillOff = transform( "填充已关闭" );
        FillDoesNotApply = transform( "填充仅适用于矩形、椭圆、多边形、步骤标记和形状笔形状" );
    }

    public override string RestartArrowLabels { get; }

    public override string Standard { get; }

    public override string Pointy { get; }

    public override string Curved { get; }

    public override string End { get; }

    public override string Start { get; }

    public override string Both { get; }

    public override string RestartCalloutNumbers { get; }

    public override string Style { get; }

    public override string LastPropertyEditDoesNotApply { get; }

    public override string Font { get; }

    public override string Fonts { get; }

    public override string ChooseAFontFamilyFirst { get; }

    public override string ChooseAValueFirst { get; }

    public override string FontCatalogueIsLoadingTryAgainShortly { get; }

    public override string NoFontsConfiguredToCycleThrough { get; }

    public override string NoInstalledCycleFonts { get; }

    public override string SelectADrawingFirst { get; }

    public override string PresetChangedForThisRun { get; }

    public override string FillOn { get; }

    public override string FillOff { get; }

    public override string FillDoesNotApply { get; }
}
