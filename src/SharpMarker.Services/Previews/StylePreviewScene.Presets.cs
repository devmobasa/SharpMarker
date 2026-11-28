using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;

namespace SharpMarker.Services.Previews;

public static partial class StylePreviewScene
{
    private const float PresetNoteWrap = 80;

    public static Scene BuildPreset( PresetSlot slot, StylePreviewText text )
    {
        var sample = PresetShape( slot, text );
        if ( slot.Tool == Tool.Redaction )
        {
            // The real filter reads the document prefix, so its sample ink must precede it in this same scene.
            var ink = Stroke( RedactionSample.InkStyle, StrokeKind.Pen, PresetSample.PenOrigin, Wave, 0 );

            return Scene.Create( text.Title ) with { Shapes = [ink, sample] };
        }

        return Scene.Create( text.Title ) with { Shapes = [sample] };
    }

    private static Shape PresetShape( PresetSlot slot, StylePreviewText text ) => slot.Tool switch
    {
        Tool.Pen or Tool.ShapePen => Stroke( slot.Style, StrokeKind.Pen, PresetSample.PenOrigin, Wave, slot.SmoothingPasses ),
        Tool.Highlighter => PresetHighlighter( slot.Style ),
        Tool.Arrow => Arrow( slot.Style, slot.Arrow ?? new( ), PresetSample.LineOrigin, PresetSample.LineEnd ),
        Tool.Line => new LineShape
        {
            Id = ShapeId.New( ),
            Placement = new( PresetSample.LineOrigin, 0 ),
            Style = slot.Style,
            End = PresetSample.LineEnd
        },
        Tool.Rectangle => new RectangleShape
        {
            Id = ShapeId.New( ),
            Placement = new( PresetSample.BoxOrigin, 0 ),
            Style = slot.Style,
            Size = PresetSample.BoxSize
        },
        Tool.Ellipse => new EllipseShape
        {
            Id = ShapeId.New( ),
            Placement = new( PresetSample.BoxOrigin, 0 ),
            Style = slot.Style,
            Size = PresetSample.BoxSize
        },
        Tool.Text => PresetText( slot, text.Letters ),
        Tool.Callout => new CalloutShape
        {
            Id = ShapeId.New( ),
            Placement = new( PresetSample.CalloutOrigin, 0 ),
            Style = slot.Style,
            Radius = PresetSample.CalloutRadius,
            Number = 1
        },
        Tool.Stamp => new StampShape
        {
            Id = ShapeId.New( ),
            Placement = new( PresetSample.CalloutOrigin, 0 ),
            Style = slot.Style,
            Glyph = slot.StampGlyph,
            Size = PresetSample.CalloutRadius * 2
        },
        Tool.Polygon => new PolygonShape
        {
            Id = ShapeId.New( ),
            Placement = new( PresetSample.PolygonOrigin, 0 ),
            Style = slot.Style,
            Vertices = [new( 0, 120 ), new( 100, 0 ), new( 200, 120 )]
        },
        Tool.Redaction => PresetRedaction( slot ),
        _ => Text( text.NoPreview( slot.Tool ), PlaceholderSample.Style,
            new( slot.Text.Family, PlaceholderSample.FontSize ), PresetSample.TextOrigin )
    };

    private static RedactionShape PresetRedaction( PresetSlot slot )
    {
        var settings = slot.Redaction ?? new RedactionDefaults( );

        return new( )
        {
            Id = ShapeId.New( ),
            Placement = new( RedactionSample.Origin, 0 ),
            Style = slot.Style,
            Mode = settings.Mode,
            Area = new( settings.Area, RedactionSample.Size ),
            Strength = settings.Strength
        };
    }

    private static class RedactionSample
    {
        internal static readonly Point2 Origin = new( 150, 52 );

        internal static readonly Size2 Size = new( 100, 72 );

        internal static readonly Style InkStyle = new( new( 255, 64, 64 ), 6, null, 1, LineCap.Round, LineJoin.Round );
    }

    private static class PlaceholderSample
    {
        internal const float FontSize = 20;

        internal static readonly Style Style = new( new( 128, 128, 128 ), 1, null, 1, LineCap.Round, LineJoin.Round );
    }

    private static StrokeShape PresetHighlighter( Style style ) =>
        Stroke( style, StrokeKind.Highlighter, PresetSample.HighlighterOrigin, [new( 0, 0 ), PresetSample.HighlighterEnd], 0 );

    private static TextShape PresetText( PresetSlot slot, string letters )
    {
        var style = slot.Text;
        if ( slot.StickyNote )
        {
            style = slot.Text with { Background = slot.NoteColor ?? StickyNotes.DefaultColor, Halo = false };
        }

        var shape = Text( letters, slot.Style, style, PresetSample.TextOrigin );

        return slot.StickyNote ? shape with { WrapWidth = PresetNoteWrap } : shape;
    }
}
