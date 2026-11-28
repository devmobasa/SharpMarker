namespace SharpMarker.Interaction.Localization;

public sealed partial class SimplifiedChinesePropertiesText : PropertiesText
{
    public SimplifiedChinesePropertiesText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        VisualOnlyHint = transform( "模糊和像素化仅提供视觉效果。敏感内容请用安全遮盖或涂黑。" );
        _objects = transform( "{0} 个对象" );
        _kinds = transform( "{0} 种类型" );
        _note = transform( "{0} 便签" );
        _nextColorPalette = transform( "下一调色板 · {0}" );
        ClosePropertiesFirst = transform( "先关闭属性" );
        LockedUnlockItToChangeTheseSettings = transform( "已锁定。解锁后可更改设置。" );
        TheSelectionIsLocked = transform( "选区已锁定" );
        Locked = transform( "已锁定" );
        Grouped = transform( "已组合" );
        Style = transform( "样式" );
        Color = transform( "颜色" );
        Fill = transform( "填充" );
        RemoveFill = transform( "移除填充" );
        AddFill = transform( "添加填充" );
        Remove = transform( "移除" );
        Add = transform( "添加" );
        Text = transform( "文本" );
        MixedFonts = transform( "混合字体…" );
        EditText = transform( "编辑文本" );
        Background = transform( "背景" );
        RemoveBackground = transform( "移除背景" );
        AddBackground = transform( "添加背景" );
        Shape = transform( "形状" );
        ClearLabel = transform( "清除标签" );
        CropImage = transform( "裁剪图像" );
        ResetCrop = transform( "重置裁剪" );
        RetryImage = transform( "重试图像" );
        Transform = transform( "变换" );
        Arrange = transform( "排列" );
        Object = transform( "对象" );
        Duplicate = transform( "创建副本" );
        Lock = transform( "锁定" );
        UnlockSelection = transform( "解锁选区" );
        LockSelection = transform( "锁定选区" );
        Group = transform( "组合" );
        Ungroup = transform( "取消组合" );
        Delete = transform( "删除" );
        Presets = transform( "预设" );
        NextPreset = transform( "下一预设" );
        Apply = transform( "应用" );
        Save = transform( "保存…" );
        Palette = transform( "调色板" );
        ToolSettings = transform( "工具设置" );
        Eraser = transform( "橡皮擦" );
        Mode = transform( "模式" );
        Brush = transform( "笔刷" );
        EraseWholeObjects = transform( "擦除整个对象" );
        Pixel = transform( "像素" );
        PixelEraserHint = transform( "擦除画笔和荧光笔的部分笔迹；其他对象保持完整" );
        Round = transform( "圆形" );
        RoundBrushHint = transform( "用圆形笔刷擦除" );
        Rectangle = transform( "矩形" );
        RectangleBrushHint = transform( "用矩形笔刷擦除：与屏幕对齐的正方形" );
        Width = transform( "宽度" );
    }

    public override string ClosePropertiesFirst { get; }

    public override string LockedUnlockItToChangeTheseSettings { get; }

    public override string TheSelectionIsLocked { get; }

    public override string Locked { get; }

    public override string Grouped { get; }

    public override string Style { get; }

    public override string Color { get; }

    public override string Fill { get; }

    public override string RemoveFill { get; }

    public override string AddFill { get; }

    public override string Remove { get; }

    public override string Add { get; }

    public override string Text { get; }

    public override string MixedFonts { get; }

    public override string EditText { get; }

    public override string Background { get; }

    public override string RemoveBackground { get; }

    public override string AddBackground { get; }

    public override string Shape { get; }

    public override string ClearLabel { get; }

    public override string CropImage { get; }

    public override string ResetCrop { get; }

    public override string RetryImage { get; }

    public override string Transform { get; }

    public override string Arrange { get; }

    public override string Object { get; }

    public override string Duplicate { get; }

    public override string Lock { get; }

    public override string UnlockSelection { get; }

    public override string LockSelection { get; }

    public override string Group { get; }

    public override string Ungroup { get; }

    public override string Delete { get; }

    public override string Presets { get; }

    public override string NextPreset { get; }

    public override string Apply { get; }

    public override string Save { get; }

    public override string Palette { get; }

    public override string ToolSettings { get; }

    public override string Eraser { get; }

    public override string Mode { get; }

    public override string Brush { get; }

    public override string EraseWholeObjects { get; }

    public override string Pixel { get; }

    public override string PixelEraserHint { get; }

    public override string Round { get; }

    public override string RoundBrushHint { get; }

    public override string Rectangle { get; }

    public override string RectangleBrushHint { get; }

    public override string Width { get; }
}
