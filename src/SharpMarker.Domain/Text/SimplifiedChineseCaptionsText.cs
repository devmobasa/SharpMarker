namespace SharpMarker.Domain;

public sealed partial class SimplifiedChineseCaptionsText : CaptionsText
{
    public SimplifiedChineseCaptionsText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        Stamp = "印章";
        Glyph = "图案";
        Size = "大小";
        StampGlyphs = new Dictionary<StampGlyph, string>
        {
            [StampGlyph.Check] = "勾选",
            [StampGlyph.Cross] = "叉号",
            [StampGlyph.Question] = "问号",
            [StampGlyph.Exclamation] = "感叹号",
            [StampGlyph.Star] = "星形",
            [StampGlyph.Heart] = "爱心",
            [StampGlyph.ThumbUp] = "点赞",
            [StampGlyph.Flag] = "旗帜"
        };
        Radius = transform( "半径" );
        StickyNote = transform( "便签" );
        Text = transform( "文本" );
        FontSize = transform( "字号" );
        Weight = transform( "字重" );
        Italic = transform( "斜体" );
        TextHalo = transform( "文本光晕" );
        FontFamily = transform( "字体族" );
        Background = transform( "背景" );
        Strength = transform( "强度" );
        Mode = transform( "模式" );
        Area = transform( "区域" );
        Style = transform( "样式" );
        Heads = transform( "箭头端点" );
        Bend = transform( "弯曲" );
        HeadLength = transform( "箭头长度" );
        HeadAngle = transform( "箭头角度" );
        Label = transform( "标签" );
        Highlighter = transform( "荧光笔" );
        PenStroke = transform( "画笔笔画" );
        Triangle = transform( "三角形" );
        Parallelogram = transform( "平行四边形" );
        Rhombus = transform( "菱形" );
        FreeformPolygon = transform( "自由多边形" );
        Polygon = transform( "多边形" );
        Sides = transform( "边数" );
        Stroke = transform( "笔画" );
        Line = transform( "直线" );
        Arrow = transform( "箭头" );
        Rectangle = transform( "矩形" );
        Ellipse = transform( "椭圆" );
        Callout = transform( "步骤标记" );
        Image = transform( "图像" );
        Redaction = transform( "遮盖" );
        Color = transform( "颜色" );
        Width = transform( "宽度" );
        Fill = transform( "填充" );
        Opacity = transform( "不透明度" );
        Rotation = transform( "旋转" );
        Standard = transform( "标准" );
        Pointy = transform( "尖头" );
        Curved = transform( "弯曲" );
        End = transform( "终点" );
        Start = transform( "起点" );
        Both = transform( "两端" );
        Secure = transform( "安全遮盖" );
        BlackOut = transform( "涂黑" );
        BlurVisualOnly = transform( "模糊 · 仅视觉效果" );
        Blur = transform( "模糊" );
        PixelateVisualOnly = transform( "像素化 · 仅视觉效果" );
        Pixelate = transform( "像素化" );
        Select = transform( "选择" );
        Pen = transform( "画笔" );
        ShapePen = transform( "形状笔" );
        Eraser = transform( "橡皮擦" );
        Laser = transform( "激光" );
        Spotlight = transform( "聚光灯" );
        ClickHighlights = transform( "点击高亮" );
    }


    public override string Stamp { get; }

    public override string Glyph { get; }

    public override string Size { get; }

    public override IReadOnlyDictionary<StampGlyph, string> StampGlyphs { get; }

    public override string Radius { get; }

    public override string StickyNote { get; }

    public override string Text { get; }

    public override string FontSize { get; }

    public override string Weight { get; }

    public override string Italic { get; }

    public override string TextHalo { get; }

    public override string FontFamily { get; }

    public override string Background { get; }

    public override string Strength { get; }

    public override string Mode { get; }

    public override string Area { get; }


    public override string Style { get; }

    public override string Heads { get; }

    public override string Bend { get; }

    public override string HeadLength { get; }

    public override string HeadAngle { get; }

    public override string Label { get; }

    public override string Highlighter { get; }

    public override string PenStroke { get; }

    public override string Triangle { get; }

    public override string Parallelogram { get; }

    public override string Rhombus { get; }

    public override string FreeformPolygon { get; }

    public override string Polygon { get; }

    public override string Sides { get; }


    public override string Stroke { get; }

    public override string Line { get; }

    public override string Arrow { get; }

    public override string Rectangle { get; }

    public override string Ellipse { get; }

    public override string Callout { get; }

    public override string Image { get; }

    public override string Redaction { get; }


    public override string Color { get; }

    public override string Width { get; }

    public override string Fill { get; }

    public override string Opacity { get; }

    public override string Rotation { get; }



    public override string Standard { get; }

    public override string Pointy { get; }

    public override string Curved { get; }

    public override string End { get; }

    public override string Start { get; }

    public override string Both { get; }

    public override string Secure { get; }

    public override string BlackOut { get; }

    public override string BlurVisualOnly { get; }

    public override string Blur { get; }

    public override string PixelateVisualOnly { get; }

    public override string Pixelate { get; }

    public override string Select { get; }

    public override string Pen { get; }

    public override string ShapePen { get; }

    public override string Eraser { get; }

    public override string Laser { get; }

    public override string Spotlight { get; }

    public override string ClickHighlights { get; }
}
