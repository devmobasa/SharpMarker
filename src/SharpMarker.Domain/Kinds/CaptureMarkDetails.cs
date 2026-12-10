namespace SharpMarker.Domain.Kinds;

/// <summary>The authored text, labels and arrow attachments a raster alone cannot describe.</summary>
public readonly record struct CaptureMarkDetails( string? Text, int? Callout, int? ArrowLabel, ShapeId? ArrowTarget, ShapeId? ArrowStartTarget )
{
    public static CaptureMarkDetails For( Shape shape ) => shape switch
    {
        TextShape text => new( text.Text, null, null, null, null ),
        CalloutShape callout => new( null, callout.Number, null, null, null ),
        ArrowShape { Heads: ArrowHeads.Start } arrow => new( null, null, arrow.Label, arrow.StartAttachment, null ),
        ArrowShape { Heads: ArrowHeads.Both } arrow => new( null, null, arrow.Label, arrow.EndAttachment, arrow.StartAttachment ),
        ArrowShape arrow => new( null, null, arrow.Label, arrow.EndAttachment, null ),
        _ => default
    };
}
