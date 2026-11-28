namespace SharpMarker.Domain.Kinds;

internal static class ShapeCaptions
{
    internal static string For( string typeName ) => typeName switch
    {
        DrawingKindNames.Stroke => DomainText.Captions.Stroke,
        DrawingKindNames.Line => DomainText.Captions.Line,
        DrawingKindNames.Arrow => DomainText.Captions.Arrow,
        DrawingKindNames.Rectangle => DomainText.Captions.Rectangle,
        DrawingKindNames.Ellipse => DomainText.Captions.Ellipse,
        DrawingKindNames.Polygon => DomainText.Captions.Polygon,
        DrawingKindNames.Stamp => DomainText.Captions.Stamp,
        DrawingKindNames.Callout => DomainText.Captions.Callout,
        DrawingKindNames.Image => DomainText.Captions.Image,
        DrawingKindNames.Text => DomainText.Captions.Text,
        DrawingKindNames.Redaction => DomainText.Captions.Redaction,
        _ => typeName
    };
}
