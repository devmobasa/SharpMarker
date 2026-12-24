using System.Globalization;

namespace SharpMarker.Interaction.Localization;

/// <summary>Toolbar style rows: captions, sliders and tooltips.</summary>
public sealed partial class ToolbarStylesText
{
    public required string Color { get; init; }

    public required string ColorChooseAnyColor { get; init; }

    public required string EraserSize { get; init; }

    public required string Thickness { get; init; }

    public required string Opacity { get; init; }

    public required string TextSize { get; init; }

    public required string Fill { get; init; }

    public required string FillTheShapeWithItsColour { get; init; }

    public required string PenFeel { get; init; }

    public required string FontFamilySearchInstalledFonts { get; init; }

    public required string FillColor { get; init; }

    public required string TickFillToChooseItsColor { get; init; }

    public required string FillColorChooseTheFill { get; init; }

    public required string Object { get; init; }

    public required string EraseWholeObjects { get; init; }

    public required string Pixel { get; init; }

    public required string PixelEraserHint { get; init; }

    public required string Round { get; init; }

    public required string RoundBrushHint { get; init; }

    public required string Rectangle { get; init; }

    public required string RectangleBrushHint { get; init; }

    public required string ArrowHeadAtTheStart { get; init; }

    public required string ArrowHeadsAtBothEnds { get; init; }

    public required string ArrowHeadAtTheEnd { get; init; }

    public required string Numbered { get; init; }

    public required string NumberFutureArrows { get; init; }

    public required string RestartAt1 { get; init; }

    public required string Sides { get; init; }

    public required string StickyNote { get; init; }

    public required string StickyNoteClickToPlace { get; init; }

    public required string NoteColor { get; init; }

    public required string NoteColorChooseAnyColor { get; init; }

    public required string Secure { get; init; }

    public required string Black { get; init; }

    public required string BlackOut { get; init; }

    public required string Blur { get; init; }

    public required string BlurVisualOnly { get; init; }

    public required string Pixelate { get; init; }

    public required string PixelateVisualOnly { get; init; }

    public required string Rect { get; init; }

    public required string RectangleArea { get; init; }

    public required string Ellipse { get; init; }

    public required string EllipseArea { get; init; }

    public required string Strength { get; init; }

    public required string Magnification { get; init; }

    public required string MagnifyTheSpotlightOpening { get; init; }

    public required string FreezeForPreview { get; init; }

    public required string SpotlightMagnificationClickToTypeScrollToAdjust { get; init; }

    public required string HighlightRingSize { get; init; }

    public required string HighlightRingSizeClickToTypeScrollToAdjust { get; init; }

    // Details
    public required string Selection { get; init; }

    public required string NextStroke { get; init; }

    public required string NextText { get; init; }

    public required string NextRedaction { get; init; }

    public required string EraserBrush { get; init; }

    public required string NextShape { get; init; }

    public required string QuickColorHintFormat { get; init; }

    public required string FillSwatchFormat { get; init; }

    public required string SwatchFormat { get; init; }

    public required string SizeOfFormat { get; init; }

    public required string SliderOfFormat { get; init; }

    public required string ValueHintFormat { get; init; }

    public required string ArrowHintFormat { get; init; }

    public required string RestartArrowFormat { get; init; }

    public required string RestartArrowUnchangedFormat { get; init; }

    public required string RestartCalloutFormat { get; init; }

    public required string RestartCalloutUnchangedFormat { get; init; }

    public required string VisualRedactionFormat { get; init; }

    // Readable
    /// <summary>The colour button's tooltip while its colour is hard to see on the page's board, naming the board.</summary>
    public required string ColorHardToSeeOnFormat { get; init; }

    public string QuickColorHint( string label, string keys ) =>
        string.Format( CultureInfo.InvariantCulture, QuickColorHintFormat, label, keys );

    public string SwatchHint( string color, bool fill ) =>
        string.Format( CultureInfo.InvariantCulture, fill ? FillSwatchFormat : SwatchFormat, color );

    public string SliderHint( string label, string target, bool eraser ) =>
        string.Format( CultureInfo.InvariantCulture, eraser ? SizeOfFormat : SliderOfFormat, label, target );

    public string ValueHint( string label ) =>
        string.Format( CultureInfo.InvariantCulture, ValueHintFormat, label );

    public string ArrowHint( string caption ) =>
        string.Format( CultureInfo.InvariantCulture, ArrowHintFormat, caption );

    public string RestartArrow( int next ) =>
        string.Format( CultureInfo.InvariantCulture, next > 1 ? RestartArrowFormat : RestartArrowUnchangedFormat, next );

    public string RestartCallout( int next ) =>
        string.Format( CultureInfo.InvariantCulture, next > 1 ? RestartCalloutFormat : RestartCalloutUnchangedFormat, next );

    public string VisualRedactionHint( string caption ) =>
        string.Format( CultureInfo.InvariantCulture, VisualRedactionFormat, caption );

    public string ColorHardToSeeOn( string board ) =>
        string.Format( CultureInfo.InvariantCulture, ColorHardToSeeOnFormat, board );
}
