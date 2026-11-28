using System.Collections.Frozen;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Presentation;
using SharpMarker.Interaction.Runtime.Host;

namespace SharpMarker.Interaction.Localization;

public sealed class SimplifiedChineseLabelText : LabelText
{
    private static readonly IReadOnlyDictionary<PresentationMode, string> PresentationNames = new Dictionary<PresentationMode, string>
    {
        [PresentationMode.None] = "无",
        [PresentationMode.Laser] = "激光",
        [PresentationMode.Spotlight] = "聚光灯",
        [PresentationMode.Highlight] = "高亮指针"
    };

    private readonly string _solid;

    private readonly string _position;

    public SimplifiedChineseLabelText( Func<string, string>? transform = null ) : base( PresentationNames, transform ?? (static value => value) )
    {
        transform ??= static value => value;
        QuickColors = new SharpMarker.Domain.SimplifiedChineseColorCaptionsText( transform );
        Image = transform( "图像" );
        Whiteboard = transform( "白板" );
        Blackboard = transform( "黑板" );
        Transparent = transform( "透明" );
        _solid = transform( "纯色 {0}" );
        _position = transform( "{0}/{1}" );

        var captions = new SimplifiedChineseCaptionsText( );
        var tools = new Dictionary<Tool, string>
        {
            [Tool.Select] = captions.Select,
            [Tool.Pen] = captions.Pen,
            [Tool.ShapePen] = captions.ShapePen,
            [Tool.Highlighter] = captions.Highlighter,
            [Tool.Line] = captions.Line,
            [Tool.Arrow] = captions.Arrow,
            [Tool.Rectangle] = captions.Rectangle,
            [Tool.Ellipse] = captions.Ellipse,
            [Tool.Callout] = captions.Callout,
            [Tool.Stamp] = captions.Stamp,
            [Tool.Text] = captions.Text,
            [Tool.Eraser] = captions.Eraser,
            [Tool.Laser] = captions.Laser,
            [Tool.Spotlight] = captions.Spotlight,
            [Tool.ClickHighlights] = captions.ClickHighlights,
            [Tool.Image] = captions.Image,
            [Tool.Polygon] = captions.Polygon,
            [Tool.Redaction] = captions.Redaction
        };

        Colors = ColorCaptions( transform );
        Tools = Map( tools, transform );

        Erasers = Map( new Dictionary<EraserMode, string>
        {
            [EraserMode.Object] = "对象橡皮擦",
            [EraserMode.Pixel] = "像素橡皮擦"
        }, transform );

        Papers = Map( new Dictionary<PaperKind, string>
        {
            [PaperKind.Plain] = "空白",
            [PaperKind.Grid] = "网格",
            [PaperKind.Dots] = "点阵",
            [PaperKind.Lines] = "横线",
            [PaperKind.IsometricLines] = "等距网格",
            [PaperKind.IsometricDots] = "等距点阵"
        }, transform );
    }

    private static FrozenDictionary<T, string> Map<T>( Dictionary<T, string> values, Func<string, string> transform ) where T : notnull =>
        values.ToFrozenDictionary( pair => pair.Key, pair => transform( pair.Value ) );

    private static FrozenDictionary<Rgba, string> ColorCaptions( Func<string, string> transform )
    {
        var captions = new SimplifiedChineseColorCaptionsText( transform );

        var colors = new Dictionary<Rgba, string>
        {
            [BoardColors.Whiteboard] = captions.White,
            [BoardColors.Cream] = captions.Cream,
            [BoardColors.Blackboard] = captions.Black,
            [BoardColors.Slate] = captions.Slate,
            [BoardColors.Chalk] = captions.ChalkGreen,
            [BoardColors.Blueprint] = captions.Blueprint,
            [BoardColors.Cork] = captions.Cork
        };

        var notes = new Dictionary<string, string>( StringComparer.Ordinal )
        {
            [SharpMarker.Domain.PropertyNames.Yellow] = captions.Yellow,
            [SharpMarker.Domain.PropertyNames.Orange] = captions.Orange,
            [LocalNames.Pink] = captions.Pink,
            [SharpMarker.Domain.PropertyNames.Purple] = captions.Purple,
            [SharpMarker.Domain.PropertyNames.Blue] = captions.Blue,
            [SharpMarker.Domain.PropertyNames.Green] = captions.Green
        };

        foreach ( var note in SharpMarker.Domain.Kinds.StickyNotes.Colors )
        {
            colors.Add( note.Color, notes[note.Key] );
        }

        return colors.ToFrozenDictionary( );
    }

    internal override SharpMarker.Domain.ColorCaptionsText QuickColors { get; }

    public override IReadOnlyDictionary<Tool, string> Tools { get; }

    public override IReadOnlyDictionary<EraserMode, string> Erasers { get; }

    public override IReadOnlyDictionary<PaperKind, string> Papers { get; }

    public override IReadOnlyDictionary<Rgba, string> Colors { get; }

    public override string Image { get; }

    public override string Whiteboard { get; }

    public override string Blackboard { get; }

    public override string Transparent { get; }

    public override string Solid( string color ) => string.Format( System.Globalization.CultureInfo.InvariantCulture, _solid, color );

    public override string PagePosition( int position, int count ) => string.Format( System.Globalization.CultureInfo.InvariantCulture,
         _position, position, count );
}

file static class LocalNames
{
    internal const string Pink = "pink";
}
