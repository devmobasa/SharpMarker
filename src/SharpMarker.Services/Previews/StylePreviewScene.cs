using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Sessions;
using SharpMarker.Interaction.Tools;

namespace SharpMarker.Services.Previews;

/// <summary>Pure sample geometry; tool styles and finishing follow the overlay's new-stroke path.</summary>
public static partial class StylePreviewScene
{
    public const int Width = 400;

    public const int Height = 176;

    private const float TextFitSize = 64;

    private const float HighlightTextSize = 15;

    private static readonly ImmutableArray<Point2> Wave =
    [
        new( 0, 0 ), new( 8, -15 ), new( 17, -24 ), new( 25, -34 ), new( 35, -39 ), new( 43, -44 ),
        new( 54, -42 ), new( 63, -39 ), new( 73, -32 ), new( 82, -26 ), new( 91, -18 ), new( 100, -10 ),
        new( 110, -6 ), new( 120, -3 ), new( 131, -5 ), new( 143, -8 ), new( 155, -14 ), new( 168, -22 ),
        new( 180, -34 ), new( 191, -44 ), new( 202, -54 )
    ];

    public static Scene Build( AppConfig config, StylePreviewText text )
    {
        var tools = SessionDefaults.DefaultTools( config );
        var pen = Stroke( tools.StyleFor( Tool.Pen ), StrokeKind.Pen, DrawingSample.PenOrigin, Wave, tools.SmoothingPasses );
        var highlight = Highlight( tools );
        var highlightLabel = HighlightLabel( tools, text );
        var arrow = Arrow( tools.StyleFor( Tool.Arrow ), tools.Arrow, DrawingSample.ArrowOrigin, DrawingSample.ArrowEnd );
        var label = Text( text.Label, tools.StyleFor( Tool.Text ), PreviewText( tools.Text ), DrawingSample.LabelOrigin );

        return Scene.Create( text.Title ) with { Shapes = [pen, highlight, highlightLabel, arrow, label] };
    }

    private static TextStyle PreviewText( TextStyle style ) => style with { Size = style.Size / (1 + style.Size / TextFitSize) };

    private static StrokeShape Highlight( ToolSettings tools ) => Stroke( tools.StyleFor( Tool.Highlighter ), StrokeKind.Highlighter,
        DrawingSample.HighlighterOrigin, [new( 0, 0 ), DrawingSample.HighlighterEnd], 0 );

    private static TextShape HighlightLabel( ToolSettings tools, StylePreviewText text ) =>
        Text( text.Highlighter, tools.StyleFor( Tool.Text ), tools.Text with { Size = HighlightTextSize }, DrawingSample.HighlighterTextOrigin );

    private static StrokeShape Stroke( Style style, StrokeKind kind, Point2 origin, ImmutableArray<Point2> points, int smoothing )
    {
        var stroke = new StrokeShape
        {
            Id = ShapeId.New( ),
            Placement = new( origin, 0 ),
            Style = style,
            Kind = kind,
            Points = points
        };

        return StrokeSmoothing.Finish( stroke, smoothing );
    }

    private static ArrowShape Arrow( Style style, ArrowDefaults arrow, Point2 origin, Point2 end ) => new( )
    {
        Id = ShapeId.New( ),
        Placement = new( origin, 0 ),
        Style = style,
        End = end,
        ArrowStyle = arrow.Style,
        Heads = arrow.Heads,
        Bend = arrow.Bend,
        HeadLength = arrow.HeadLength,
        HeadAngle = arrow.HeadAngle
    };

    private static TextShape Text( string label, Style style, TextStyle text, Point2 origin ) => new( )
    {
        Id = ShapeId.New( ),
        Placement = new( origin, 0 ),
        Style = style,
        Text = label,
        TextStyle = text
    };
}
