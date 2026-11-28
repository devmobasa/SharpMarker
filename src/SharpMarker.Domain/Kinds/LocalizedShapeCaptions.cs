namespace SharpMarker.Domain.Kinds;

/// <summary>Kind-owned caption dispatch keeps concrete shape classification at the domain boundary.</summary>
public static class LocalizedShapeCaptions
{
    public static string ShapeName( this CaptionsText captions, Shape shape, IShapeKind kind )
    {
        if ( shape is TextShape text )
        {
            return StickyNotes.IsNote( text ) ? captions.StickyNote : captions.Text;
        }

        if ( shape is StrokeShape stroke )
        {
            return stroke.Kind == StrokeKind.Highlighter ? captions.Highlighter : captions.PenStroke;
        }

        if ( shape is PolygonShape polygon )
        {
            return captions.PolygonNames[polygon.Generator.Kind];
        }

        return captions.ShapeNames.GetValueOrDefault( kind.TypeName, kind.DisplayName( shape ) );
    }
}
