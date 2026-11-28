namespace SharpMarker.Config;

/// <summary>How new redactions hide what is under them; existing redactions keep their own style.</summary>
public enum DefaultRedactionStyle
{
    Secure, Blur, Pixelate, BlackOut
}

/// <summary>What the eraser removes when a session starts: whole objects, or the ink under a pixel brush.</summary>
public enum DefaultEraserMode
{
    Object, Pixel
}

/// <summary>The pixel eraser's brush when a session starts: round, or Wayscriber's rectangle, a square upright on the screen.</summary>
public enum DefaultEraserShape
{
    Round, Rectangle
}

/// <summary>
/// What a text halo contrasts with: the text's own colour, black under light text and white under dark, or, as in Wayscriber, what lies
/// under the text where that is known, a board, a picture or a frozen desktop, and the text's colour over the live desktop.
/// </summary>
public enum TextHaloColor
{
    Ink, Background
}

/// <summary>
/// Wayscriber's remaining drawing defaults. Like the arrow defaults they seed new sessions and Reset tool defaults, while restored sessions
/// keep their own tool choices; the Shape Pen chip, the undo limit and the click tolerance apply at once.
/// </summary>
public sealed partial record DrawingConfig
{
    /// <summary>The highlighter's starting opacity, which multiplies its colour's alpha, as Wayscriber's <c>marker_opacity</c>.</summary>
    public float HighlighterOpacity { get; init; } = DrawingDefaultLimits.DefaultHighlighterOpacity;

    /// <summary>The side count of new regular polygons.</summary>
    public int PolygonSides { get; init; } = DrawingDefaultLimits.DefaultPolygonSides;

    /// <summary>The side of a stamp placed by a click, in logical pixels.</summary>
    public float StampSize { get; init; } = DrawingDefaultLimits.DefaultStampSize;

    public DefaultRedactionStyle RedactionStyle { get; init; } = DefaultRedactionStyle.Secure;

    public DefaultEraserMode EraserMode { get; init; } = DefaultEraserMode.Object;

    /// <summary>The eraser's starting width; 0 follows the pen at four times its default thickness.</summary>
    public float EraserSize { get; init; }

    /// <summary>The pixel eraser's brush when a session starts; a reload that changes it changes the brush at once.</summary>
    public DefaultEraserShape EraserShape { get; init; } = DefaultEraserShape.Round;

    /// <summary>New rectangles, ellipses, polygons and Shape Pen shapes start filled with their colour; callouts always are.</summary>
    public bool FillShapes { get; init; }

    /// <summary>The weight of new text, 100–900: 400 is regular and 700 bold.</summary>
    public int FontWeight { get; init; } = DrawingDefaultLimits.DefaultFontWeight;

    public bool FontItalic { get; init; }

    /// <summary>New text sits on a translucent box that contrasts with the default colour.</summary>
    public bool TextBackground { get; init; }

    /// <summary>New text has a contrasting outline, so it reads over busy windows.</summary>
    public bool TextHalo { get; init; } = true;

    /// <summary>What text halos contrast with, as they are shown and exported; text keeps its own halo setting.</summary>
    public TextHaloColor TextHaloColor { get; init; } = TextHaloColor.Ink;

    /// <summary>The Shape Pen briefly names the shape it recognized.</summary>
    public bool ShapeRecognitionFeedback { get; init; } = true;

    /// <summary>How many steps each page can undo.</summary>
    public int UndoLimit { get; init; } = DrawingDefaultLimits.DefaultUndoLimit;

    /// <summary>How near a click must land to a shape to select it, in screen pixels.</summary>
    public float HitTolerance { get; init; } = DrawingDefaultLimits.DefaultHitTolerance;

    private DrawingConfig WithNormalizedDefaults( ) => this with
    {
        HighlighterOpacity = ConfigValues.Clamp( HighlighterOpacity, DrawingDefaultLimits.MinimumHighlighterOpacity,
            DrawingDefaultLimits.MaximumHighlighterOpacity, DrawingDefaultLimits.DefaultHighlighterOpacity ),
        PolygonSides = Math.Clamp( PolygonSides, DrawingDefaultLimits.MinimumPolygonSides, DrawingDefaultLimits.MaximumPolygonSides ),
        StampSize = ConfigValues.Clamp( StampSize, DrawingDefaultLimits.MinimumStampSize, DrawingDefaultLimits.MaximumStampSize,
            DrawingDefaultLimits.DefaultStampSize ),
        RedactionStyle = Enum.IsDefined( RedactionStyle ) ? RedactionStyle : DefaultRedactionStyle.Secure,
        EraserMode = Enum.IsDefined( EraserMode ) ? EraserMode : DefaultEraserMode.Object,
        EraserSize = EraserSize == 0 ? 0 : ConfigValues.Clamp( EraserSize, MinThickness, MaxThickness, 0 ),
        EraserShape = Enum.IsDefined( EraserShape ) ? EraserShape : DefaultEraserShape.Round,
        TextHaloColor = Enum.IsDefined( TextHaloColor ) ? TextHaloColor : TextHaloColor.Ink,
        FontWeight = Math.Clamp( FontWeight, DrawingDefaultLimits.MinimumFontWeight, DrawingDefaultLimits.MaximumFontWeight ),
        UndoLimit = Math.Clamp( UndoLimit, DrawingDefaultLimits.MinimumUndoLimit, DrawingDefaultLimits.MaximumUndoLimit ),
        HitTolerance = ConfigValues.Clamp( HitTolerance, DrawingDefaultLimits.MinimumHitTolerance, DrawingDefaultLimits.MaximumHitTolerance,
            DrawingDefaultLimits.DefaultHitTolerance )
    };
}

/// <summary>The ranges of the drawing defaults, shared by the configuration, Settings and the commands that step them.</summary>
public static class DrawingDefaultLimits
{
    public const float DefaultThickness = 6;

    public const float DefaultMinThickness = 1;

    public const float DefaultMaxThickness = 50;

    /// <summary>The thinnest any of the three widths may be.</summary>
    public const float MinimumThickness = 0.5f;

    /// <summary>The largest the smallest width may be.</summary>
    public const float MaximumMinThickness = 12;

    /// <summary>The thickest any of the three widths, and the eraser, may be.</summary>
    public const float MaximumThickness = 96;

    public const float DefaultFontSize = 20;

    public const float MinimumFontSize = 8;

    public const float MaximumFontSize = 96;

    public const float DefaultHighlighterOpacity = 0.35f;

    public const float MinimumHighlighterOpacity = 0.05f;

    public const float MaximumHighlighterOpacity = 0.9f;

    public const int DefaultPolygonSides = 5;

    public const int MinimumPolygonSides = 3;

    public const int MaximumPolygonSides = 12;

    public const float DefaultStampSize = 48;

    public const float MinimumStampSize = 8;

    public const float MaximumStampSize = 1000;

    /// <summary>Pen feel's strongest smoothing; preset slots, which Domain validates, use the same top level.</summary>
    public const int MaximumSmoothingPasses = 6;

    /// <summary>Pen feel's loosest Shape Pen detection; preset slots, which Domain validates, use the same top level.</summary>
    public const int MaximumRecognitionSensitivity = 4;

    public const int DefaultFontWeight = 400;

    public const int MinimumFontWeight = 100;

    public const int MaximumFontWeight = 900;

    public const int DefaultUndoLimit = 200;

    public const int MinimumUndoLimit = 10;

    public const int MaximumUndoLimit = 1000;

    public const float DefaultHitTolerance = 6;

    public const float MinimumHitTolerance = 1;

    public const float MaximumHitTolerance = 20;

    public const int DefaultCustomSteps = 5;

    public const int MinimumCustomSteps = 1;

    public const int MaximumCustomSteps = 500;
}
