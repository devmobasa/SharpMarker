namespace SharpMarker.Domain;

/// <summary>Display captions for shape kinds, properties and their choices.</summary>
public abstract partial class CaptionsText
{

    public abstract string Stamp { get; }

    public abstract string Glyph { get; }

    public abstract string Size { get; }

    public abstract IReadOnlyDictionary<StampGlyph, string> StampGlyphs { get; }

    public abstract string Radius { get; }

    public abstract string StickyNote { get; }

    public abstract string Text { get; }

    public abstract string FontSize { get; }

    public abstract string Weight { get; }

    public abstract string Italic { get; }

    public abstract string TextHalo { get; }

    public abstract string FontFamily { get; }

    public abstract string Background { get; }

    public abstract string Strength { get; }

    public abstract string Mode { get; }

    public abstract string Area { get; }


    public abstract string Style { get; }

    public abstract string Heads { get; }

    public abstract string Bend { get; }

    public abstract string HeadLength { get; }

    public abstract string HeadAngle { get; }

    public abstract string Label { get; }

    public abstract string Highlighter { get; }

    public abstract string PenStroke { get; }

    public abstract string Triangle { get; }

    public abstract string Parallelogram { get; }

    public abstract string Rhombus { get; }

    public abstract string FreeformPolygon { get; }

    public abstract string Polygon { get; }

    public abstract string Sides { get; }


    public abstract string Stroke { get; }

    public abstract string Line { get; }

    public abstract string Arrow { get; }

    public abstract string Rectangle { get; }

    public abstract string Ellipse { get; }

    public abstract string Callout { get; }

    public abstract string Image { get; }

    public abstract string Redaction { get; }


    public abstract string Color { get; }

    public abstract string Width { get; }

    public abstract string Fill { get; }

    public abstract string Opacity { get; }

    public abstract string Rotation { get; }



    public abstract string Standard { get; }

    public abstract string Pointy { get; }

    public abstract string Curved { get; }

    public abstract string End { get; }

    public abstract string Start { get; }

    public abstract string Both { get; }

    public abstract string Secure { get; }

    public abstract string BlackOut { get; }

    public abstract string BlurVisualOnly { get; }

    public abstract string Blur { get; }

    public abstract string PixelateVisualOnly { get; }

    public abstract string Pixelate { get; }

    public abstract string Select { get; }

    public abstract string Pen { get; }

    public abstract string ShapePen { get; }

    public abstract string Eraser { get; }

    public abstract string Laser { get; }

    public abstract string Spotlight { get; }

    public abstract string ClickHighlights { get; }
}
