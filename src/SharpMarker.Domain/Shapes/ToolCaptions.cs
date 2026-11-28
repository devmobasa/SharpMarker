namespace SharpMarker.Domain;

public static class ToolCaptions
{
    /// <summary>History retains its existing English labels, including the two compact enum spellings.</summary>
    public static string HistoryName( Tool tool ) => tool switch
    {
        Tool.ShapePen => "ShapePen",
        Tool.ClickHighlights => "ClickHighlights",
        _ => Name( tool )
    };

    public static string Name( Tool tool ) => tool switch
    {
        Tool.Select => DomainText.Captions.Select,
        Tool.Pen => DomainText.Captions.Pen,
        Tool.ShapePen => DomainText.Captions.ShapePen,
        Tool.Highlighter => DomainText.Captions.Highlighter,
        Tool.Line => DomainText.Captions.Line,
        Tool.Arrow => DomainText.Captions.Arrow,
        Tool.Rectangle => DomainText.Captions.Rectangle,
        Tool.Ellipse => DomainText.Captions.Ellipse,
        Tool.Stamp => DomainText.Captions.Stamp,
        Tool.Callout => DomainText.Captions.Callout,
        Tool.Text => DomainText.Captions.Text,
        Tool.Eraser => DomainText.Captions.Eraser,
        Tool.Laser => DomainText.Captions.Laser,
        Tool.Spotlight => DomainText.Captions.Spotlight,
        Tool.ClickHighlights => DomainText.Captions.ClickHighlights,
        Tool.Image => DomainText.Captions.Image,
        Tool.Polygon => DomainText.Captions.Polygon,
        Tool.Redaction => DomainText.Captions.Redaction,
        _ => throw new ArgumentOutOfRangeException( nameof( tool ) )
    };
}
