namespace SharpMarker.Configurator;

public sealed partial class SimplifiedChinesePresetsText : PresetsText
{
    public override string Label => "标签";

    public override string QuickColors => "快捷颜色";

    public override string QuickColorsHelp => "叠层为下一次绘图提供的颜色。点击颜色可修改。指向颜色或用 Tab 选中后，可用箭头移动，用叉号移除；+ 可添加颜色。颜色键依次选择使用中调色板的前八种颜色，从红色到黑色；调色板不足八种颜色时，其余颜色键保留内置颜色。";

    public override string AddPalette => "添加调色板";

    public override string AddBuiltInPalette => "添加内置调色板";

    public override string RestorePalettes => "恢复内置调色板";

    public override string Restore => "恢复";

    public override string RestoreQuestion => "用内置调色板替换所有调色板？";

    public override string Slots => "预设槽位";

    public override string SlotsHelp => "每个槽位保留一种工具用于下一次绘图的设置。可在此更改已保存槽位的颜色、宽度和不透明度；工具本身由叠层保存。";

    public override string NamedPresets => "命名预设";

    public override string NamedPresetsHelp => "在叠层中通过保存样式预设创建。可在此重命名、排序或删除；设置在叠层中编辑。";

    public override string ResetPage => "重置此页";

    public override string PresetName => "预设名称";

    public override string Delete => "删除";

    public override string DeletePresetHelp => "删除此预设";

    public override string KeepPreset => "至少保留一个预设";

    public override string MovePresetUp => "上移预设";

    public override string MovePresetDown => "下移预设";

    public override string PaletteName => "调色板名称";

    public override string DeletePalette => "删除调色板";

    public override string DeletePaletteHelp => "删除此调色板";

    public override string KeepPalette => "至少保留一个调色板";

    public override string DeleteUnnamedPalette => "删除此调色板？";

    public override string AddColor => "添加颜色";

    public override string Color => "颜色";

    public override string WidthLabel => "宽度";

    public override string OpacityLabel => "不透明度";

    public override string Clear => "清除";

    public override string Empty => "空";

    public override string NoPalette => "至少保留一个调色板。";

    public override string NoPreset => "至少保留一个命名预设。";

    public override string NeedsName => "请填写名称。";

    public override string NeedsColor => "至少添加一种颜色。";

    public override string NoControls => "请勿包含控制字符。";

    public override string NothingSaved => "尚未保存";

    public override string PaletteKeywords => "调色板 颜色 色块";

    public override string SlotCaption => "预设槽位";

    public override string PresetCaption => "命名预设";
}
