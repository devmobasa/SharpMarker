namespace SharpMarker.Interaction.Localization;

public sealed partial class SimplifiedChineseToolbarStylesText : ToolbarStylesText
{
    public SimplifiedChineseToolbarStylesText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        _quickColorHint = transform( "{0}（{1}）" );
        _fillSwatch = transform( "{0} · 右键更改 · Shift+click 填充" );
        _swatch = transform( "{0} · 右键更改" );
        Selection = transform( "选区" );
        NextStroke = transform( "你绘制的下一笔" );
        NextText = transform( "你输入的下一段文本" );
        NextRedaction = transform( "你绘制的下一处遮盖" );
        EraserBrush = transform( "像素橡皮擦的笔刷" );
        NextShape = transform( "你绘制的下一个形状" );
        _sizeOf = transform( "{1} 的大小。" );
        _sliderOf = transform( "{1} 的 {0}。" );
        _valueHint = transform( "{0}：点击输入，滚动调整" );
        _arrowHint = transform( "{0} 箭头" );
        _restartArrow = transform( "下一箭头从 1 编号，而非 {0}" );
        _restartArrowUnchanged = transform( "下一箭头已从 1 编号" );
        _restartCallout = transform( "下一步骤标记从 1 编号，而非 {0}" );
        _restartCalloutUnchanged = transform( "下一步骤标记已从 1 编号" );
        _visualRedaction = transform( "{0} · 敏感内容请用安全遮盖或涂黑；会话保留原始内容" );
        Color = transform( "颜色" );
        ColorChooseAnyColor = transform( "颜色 · 自选颜色" );
        _colorHardToSeeOn = transform( "颜色 · 在“{0}”上难以看清" );
        EraserSize = transform( "橡皮大小" );
        Thickness = transform( "粗细" );
        Opacity = transform( "不透明度" );
        TextSize = transform( "字号" );
        Fill = transform( "填" );
        FillTheShapeWithItsColour = transform( "用形状颜色填充" );
        PenFeel = transform( "笔感" );
        FontFamilySearchInstalledFonts = transform( "字体族 · 搜索已安装字体" );
        FillColor = transform( "填充颜色" );
        TickFillToChooseItsColor = transform( "勾选填充以选色" );
        FillColorChooseTheFill = transform( "填充颜色 · 选择填充色" );
        Object = transform( "对象" );
        EraseWholeObjects = transform( "擦除整个对象" );
        Pixel = transform( "像素" );
        PixelEraserHint = transform( "擦除画笔和荧光笔的部分笔迹；其他对象保持完整" );
        Round = transform( "圆形" );
        RoundBrushHint = transform( "用圆形笔刷擦除" );
        Rectangle = transform( "矩形" );
        RectangleBrushHint = transform( "用矩形笔刷擦除：与屏幕对齐的正方形" );
        ArrowHeadAtTheStart = transform( "起点箭头端点" );
        ArrowHeadsAtBothEnds = transform( "箭头端点在两端" );
        ArrowHeadAtTheEnd = transform( "终点箭头端点" );
        Numbered = transform( "编号" );
        NumberFutureArrows = transform( "为后续箭头编号" );
        RestartAt1 = transform( "从 1 重新编号" );
        Sides = transform( "边数" );
        StickyNote = transform( "便签" );
        StickyNoteClickToPlace = transform( "便签 · 点击放置" );
        NoteColor = transform( "便签颜色" );
        NoteColorChooseAnyColor = transform( "便签颜色 · 自选颜色" );
        Secure = transform( "安全遮盖" );
        Black = transform( "黑色" );
        BlackOut = transform( "涂黑" );
        Blur = transform( "模糊" );
        BlurVisualOnly = transform( "模糊 · 仅视觉效果" );
        Pixelate = transform( "像素化" );
        PixelateVisualOnly = transform( "像素化 · 仅视觉效果" );
        Rect = transform( "矩形" );
        RectangleArea = transform( "矩形区域" );
        Ellipse = transform( "椭圆" );
        EllipseArea = transform( "椭圆区域" );
        Strength = transform( "强度" );
        Magnification = transform( "放大倍数" );
        MagnifyTheSpotlightOpening = transform( "放大聚光灯开口" );
        FreezeForPreview = transform( "冻结屏幕以预览放大倍数；开口仍未放大" );
        SpotlightMagnificationClickToTypeScrollToAdjust = transform( "聚光灯放大倍数：点击输入，滚动调整" );
        HighlightRingSize = transform( "高亮圆环大小" );
        HighlightRingSizeClickToTypeScrollToAdjust = transform( "高亮圆环大小：点击输入，滚动调整" );
    }

    public override string Color { get; }

    public override string ColorChooseAnyColor { get; }

    public override string EraserSize { get; }

    public override string Thickness { get; }

    public override string Opacity { get; }

    public override string TextSize { get; }

    public override string Fill { get; }

    public override string FillTheShapeWithItsColour { get; }

    public override string PenFeel { get; }

    public override string FontFamilySearchInstalledFonts { get; }

    public override string FillColor { get; }

    public override string TickFillToChooseItsColor { get; }

    public override string FillColorChooseTheFill { get; }

    public override string Object { get; }

    public override string EraseWholeObjects { get; }

    public override string Pixel { get; }

    public override string PixelEraserHint { get; }

    public override string Round { get; }

    public override string RoundBrushHint { get; }

    public override string Rectangle { get; }

    public override string RectangleBrushHint { get; }

    public override string ArrowHeadAtTheStart { get; }

    public override string ArrowHeadsAtBothEnds { get; }

    public override string ArrowHeadAtTheEnd { get; }

    public override string Numbered { get; }

    public override string NumberFutureArrows { get; }

    public override string RestartAt1 { get; }

    public override string Sides { get; }

    public override string StickyNote { get; }

    public override string StickyNoteClickToPlace { get; }

    public override string NoteColor { get; }

    public override string NoteColorChooseAnyColor { get; }

    public override string Secure { get; }

    public override string Black { get; }

    public override string BlackOut { get; }

    public override string Blur { get; }

    public override string BlurVisualOnly { get; }

    public override string Pixelate { get; }

    public override string PixelateVisualOnly { get; }

    public override string Rect { get; }

    public override string RectangleArea { get; }

    public override string Ellipse { get; }

    public override string EllipseArea { get; }

    public override string Strength { get; }

    public override string Magnification { get; }

    public override string MagnifyTheSpotlightOpening { get; }

    public override string FreezeForPreview { get; }

    public override string SpotlightMagnificationClickToTypeScrollToAdjust { get; }

    public override string HighlightRingSize { get; }

    public override string HighlightRingSizeClickToTypeScrollToAdjust { get; }
}
