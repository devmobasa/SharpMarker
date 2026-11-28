namespace SharpMarker.Domain;

public sealed partial class EnglishCaptionsText : CaptionsText
{
    public EnglishCaptionsText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        Stamp = transform( "Stamp" );
        Glyph = transform( "Glyph" );
        Size = transform( "Size" );
        StampGlyphs = new Dictionary<StampGlyph, string>
        {
            [StampGlyph.Check] = transform( "Check" ),
            [StampGlyph.Cross] = transform( "Cross" ),
            [StampGlyph.Question] = transform( "Question" ),
            [StampGlyph.Exclamation] = transform( "Exclamation" ),
            [StampGlyph.Star] = transform( "Star" ),
            [StampGlyph.Heart] = transform( "Heart" ),
            [StampGlyph.ThumbUp] = transform( "Thumb up" ),
            [StampGlyph.Flag] = transform( "Flag" )
        };
        Radius = transform( "Radius" );
        StickyNote = transform( "Sticky note" );
        Text = transform( "Text" );
        FontSize = transform( "Font size" );
        Weight = transform( "Weight" );
        Italic = transform( "Italic" );
        TextHalo = transform( "Text halo" );
        FontFamily = transform( "Font family" );
        Background = transform( "Background" );
        Strength = transform( "Strength" );
        Mode = transform( "Mode" );
        Area = transform( "Area" );
        Style = transform( "Style" );
        Heads = transform( "Heads" );
        Bend = transform( "Bend" );
        HeadLength = transform( "Head length" );
        HeadAngle = transform( "Head angle" );
        Label = transform( "Label" );
        Highlighter = transform( "Highlighter" );
        PenStroke = transform( "Pen stroke" );
        Triangle = transform( "Triangle" );
        Parallelogram = transform( "Parallelogram" );
        Rhombus = transform( "Rhombus" );
        FreeformPolygon = transform( "Freeform polygon" );
        Polygon = transform( "Polygon" );
        Sides = transform( "Sides" );
        Stroke = transform( "Stroke" );
        Line = transform( "Line" );
        Arrow = transform( "Arrow" );
        Rectangle = transform( "Rectangle" );
        Ellipse = transform( "Ellipse" );
        Callout = transform( "Callout" );
        Image = transform( "Image" );
        Redaction = transform( "Redaction" );
        Color = transform( "Colour" );
        Width = transform( "Width" );
        Fill = transform( "Fill" );
        Opacity = transform( "Opacity" );
        Rotation = transform( "Rotation" );
        Standard = transform( "Standard" );
        Pointy = transform( "Pointy" );
        Curved = transform( "Curved" );
        End = transform( "End" );
        Start = transform( "Start" );
        Both = transform( "Both" );
        Secure = transform( "Secure" );
        BlackOut = transform( "Black out" );
        BlurVisualOnly = transform( "Blur · visual only" );
        Blur = transform( "Blur" );
        PixelateVisualOnly = transform( "Pixelate · visual only" );
        Pixelate = transform( "Pixelate" );
        Select = transform( "Select" );
        Pen = transform( "Pen" );
        ShapePen = transform( "Shape Pen" );
        Eraser = transform( "Eraser" );
        Laser = transform( "Laser" );
        Spotlight = transform( "Spotlight" );
        ClickHighlights = transform( "Click Highlights" );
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
