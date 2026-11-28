namespace SharpMarker.Services.Persistence;

/// <summary>An opened page holds <paramref name="Count"/> shapes, more than the <paramref name="Limit"/> editing may add up to.</summary>
public readonly record struct ShapesOverLimit( int Count, int Limit );

public sealed partial class SessionStore
{
    /// <summary>Opening an overfull page reports it without changing its drawings, groups or history; the overlay explains admission.</summary>
    private LoadResult WithShapeLimit( LoadResult loaded )
    {
        var value = loaded.Value!;
        var count = value.Session.Document.Active.Shapes.Length;
        if ( count <= Policy.MaximumShapesPerPage )
        {
            return loaded;
        }

        using ( value )
        {
            return loaded with { Value = value with { ShapesOverLimit = new( count, Policy.MaximumShapesPerPage ) } };
        }
    }
}
