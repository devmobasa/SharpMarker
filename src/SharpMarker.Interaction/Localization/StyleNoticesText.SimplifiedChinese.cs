using System.Collections.Frozen;
using SharpMarker.Domain;

namespace SharpMarker.Interaction.Localization;

public sealed partial class StyleNoticesText
{
    public static StyleNoticesText SimplifiedChinese { get; } = new( )
    {
        ArrowStyles = new Dictionary<ArrowStyle, string>
        {
            [global::SharpMarker.Domain.ArrowStyle.Standard] = "标准",
            [global::SharpMarker.Domain.ArrowStyle.Pointy] = "尖头",
            [global::SharpMarker.Domain.ArrowStyle.Curved] = "弯曲"
        }.ToFrozenDictionary( ),
        RedactionModes = new Dictionary<RedactionMode, string>
        {
            [RedactionMode.Secure] = "安全遮盖",
            [RedactionMode.BlackOut] = "涂黑",
            [RedactionMode.Blur] = "模糊 · 仅视觉效果",
            [RedactionMode.Pixelate] = "像素化 · 仅视觉效果"
        }.ToFrozenDictionary( ),
        ArrowStyleFormat = "箭头样式：{0}",
        RedactionStyleFormat = "遮盖样式：{0}",
        HighlighterOpacityFormat = "荧光笔不透明度 {0}%",
        SavedPresetFormat = "已保存预设 {0}：{1}",
        PresetIsAlreadyEmptyFormat = "预设 {0} 已为空",
        ClearedPresetFormat = "已清除预设 {0}",
        PresetIsEmptySavesTheCurrentToolFormat = "预设 {0} 为空；按 {1} 可将当前工具保存到此处",
        PresetFormat = "预设 {0}",
        PresetDescriptionFormat = "预设 {0}：{1}",
        PaletteFormat = "调色板：{0}",
        DrawingPresetFormat = "绘图预设：{0}",
        UnavailableRenderingUsesAFallbackStoredTextFormat = "字体“{0}”不可用；渲染使用回退字体。已存文本保留原字体族。",
        FontsUnavailableFormat = "字体“{0}”不可用；渲染使用回退字体。已存文本保留原字体族。",
        FontIsUnavailableUsingSansFormat = "字体“{0}”不可用；改用 Sans",
        FontFormat = "字体：{0}",
        UnavailableCycleFontsSkippedFormat = "{0} · 已跳过不可用的循环字体",
        RestartArrowLabels = "重新开始箭头编号",
        Standard = "标准",
        Pointy = "尖头",
        Curved = "弯曲",
        End = "终点",
        Start = "起点",
        Both = "两端",
        RestartCalloutNumbers = "重新开始步骤标记编号",
        Style = "样式",
        LastPropertyEditDoesNotApply = "上次属性编辑不适用于此选区。",
        Font = "字体“",
        Fonts = "字体“",
        ChooseAFontFamilyFirst = "请先选择字体族",
        ChooseAValueFirst = "请先选择一个值",
        FontCatalogueIsLoadingTryAgainShortly = "正在加载字体目录；请稍后重试",
        NoFontsConfiguredToCycleThrough = "未配置循环字体",
        NoInstalledCycleFonts = "配置的循环字体均未安装；请在字体选择器中选择字体",
        SelectADrawingFirst = "请先选择绘图",
        PresetChangedForThisRun = "预设仅在本次运行中更改；暂时无法保存样式库。",
        FillOn = "填充已开启",
        FillOff = "填充已关闭",
        FillDoesNotApply = "填充仅适用于矩形、椭圆、多边形、步骤标记和形状笔形状"
    };
}
