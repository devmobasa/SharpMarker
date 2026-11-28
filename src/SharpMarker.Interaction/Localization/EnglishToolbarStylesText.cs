namespace SharpMarker.Interaction.Localization;

public sealed partial class EnglishToolbarStylesText : ToolbarStylesText
{
    public EnglishToolbarStylesText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        _quickColorHint = transform( "{0} ({1})" );
        _fillSwatch = transform( "{0} · right-click to change · Shift+click to fill" );
        _swatch = transform( "{0} · right-click to change" );
        Selection = transform( "the selection" );
        NextStroke = transform( "the next stroke you draw" );
        NextText = transform( "the next text you type" );
        NextRedaction = transform( "the next redaction you draw" );
        EraserBrush = transform( "the pixel eraser's brush" );
        NextShape = transform( "the next shape you draw" );
        _sizeOf = transform( "Size of {1}." );
        _sliderOf = transform( "{0} of {1}." );
        _valueHint = transform( "{0}: click to type, scroll to adjust" );
        _arrowHint = transform( "{0} arrow" );
        _restartArrow = transform( "Number the next arrow 1 instead of {0}" );
        _restartArrowUnchanged = transform( "The next arrow is already 1" );
        _restartCallout = transform( "Number the next callout 1 instead of {0}" );
        _restartCalloutUnchanged = transform( "The next callout is already 1" );
        _visualRedaction = transform( "{0} · use Secure or Black out for sensitive content; session retains originals" );
        Color = transform( "Colour" );
        ColorChooseAnyColor = transform( "Colour · choose any colour" );
        _colorHardToSeeOn = transform( "Colour · hard to see on {0}" );
        EraserSize = transform( "Eraser size" );
        Thickness = transform( "Thickness" );
        Opacity = transform( "Opacity" );
        TextSize = transform( "Text size" );
        Fill = transform( "Fill" );
        FillTheShapeWithItsColour = transform( "Fill the shape with its colour" );
        PenFeel = transform( "Pen feel" );
        FontFamilySearchInstalledFonts = transform( "Font family · search installed fonts" );
        FillColor = transform( "Fill colour" );
        TickFillToChooseItsColor = transform( "Tick Fill to choose its colour" );
        FillColorChooseTheFill = transform( "Fill colour · choose the fill" );
        Object = transform( "Object" );
        EraseWholeObjects = transform( "Erase whole objects" );
        Pixel = transform( "Pixel" );
        PixelEraserHint = transform( "Erase parts of pen and highlighter ink; other objects stay whole" );
        Round = transform( "Round" );
        RoundBrushHint = transform( "Erase with a round brush" );
        Rectangle = transform( "Rectangle" );
        RectangleBrushHint = transform( "Erase with a rectangle brush: a square, upright on the screen" );
        ArrowHeadAtTheStart = transform( "Arrow head at the start" );
        ArrowHeadsAtBothEnds = transform( "Arrow heads at both ends" );
        ArrowHeadAtTheEnd = transform( "Arrow head at the end" );
        Numbered = transform( "Numbered" );
        NumberFutureArrows = transform( "Number future arrows" );
        RestartAt1 = transform( "Restart at 1" );
        Sides = transform( "Sides" );
        StickyNote = transform( "Sticky note" );
        StickyNoteClickToPlace = transform( "Sticky note · click to place" );
        NoteColor = transform( "Note colour" );
        NoteColorChooseAnyColor = transform( "Note colour · choose any colour" );
        Secure = transform( "Secure" );
        Black = transform( "Black" );
        BlackOut = transform( "Black out" );
        Blur = transform( "Blur" );
        BlurVisualOnly = transform( "Blur · visual only" );
        Pixelate = transform( "Pixelate" );
        PixelateVisualOnly = transform( "Pixelate · visual only" );
        Rect = transform( "Rect" );
        RectangleArea = transform( "Rectangle area" );
        Ellipse = transform( "Ellipse" );
        EllipseArea = transform( "Ellipse area" );
        Strength = transform( "Strength" );
        Magnification = transform( "Magnification" );
        MagnifyTheSpotlightOpening = transform( "Magnify the spotlight opening" );
        FreezeForPreview = transform( "Freeze the screen to preview magnification; the opening stays unmagnified" );
        SpotlightMagnificationClickToTypeScrollToAdjust = transform( "Spotlight magnification: click to type, scroll to adjust" );
        HighlightRingSize = transform( "Highlight ring size" );
        HighlightRingSizeClickToTypeScrollToAdjust = transform( "Highlight ring size: click to type, scroll to adjust" );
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
