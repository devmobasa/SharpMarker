using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Interaction.Canvas;

namespace SharpMarker.Rendering.Painters;

/// <summary>
/// The shapes a painter set aside because they could not be painted, and the previews that could not be shown. Both hold for the very shape
/// and preview that failed: an edit or the next preview is tried again. A shape set aside is left out, but a redaction never is, as that would
/// show what it hides: a Secure cover of its area stands in for it, or one of the whole page where its area cannot be worked out.
/// </summary>
internal sealed class FailedShapes( Action<ShapeId, Exception>? onFailure, Action<ShapeId, Exception>? onPreviewFailure )
{
    /// <summary>How far the cover of a whole page reaches from the origin of the scene, in scene units: past any view of it.</summary>
    private const float PageReach = 1_000_000;

    private readonly Dictionary<ShapeId, Shape> _setAside = [];

    private readonly Dictionary<ShapeId, (Shape Source, ShapePreviewVisual Preview)> _previews = [];

    /// <summary>The cover that stands in for each failed redaction, and the redaction, as its preview shows it, that it was made for.</summary>
    private readonly Dictionary<ShapeId, (RedactionShape Of, RedactionShape Cover)> _covers = [];

    /// <summary>
    /// Whether an error is kept with its shape. It is thrown on where nobody is told of it, as in an export, and always when it is a
    /// cancellation or memory has run out.
    /// </summary>
    internal bool Keeps( Exception error ) => onFailure is not null && error is not OperationCanceledException && !IsOutOfMemory( error );

    /// <summary>Whether a shape is painted as nothing, because it was set aside and hides nothing.</summary>
    internal bool IsLeftOut( Shape shape ) => IsSetAside( shape ) && !RedactionKind.Hides( shape );

    /// <summary>Whether a preview failed and its shape is shown as saved; a redaction is covered where the preview has it instead.</summary>
    internal bool IsShownAsSaved( Shape shape, ShapePreviewVisual? preview ) => HasFailedPreview( shape, preview ) && !RedactionKind.Hides( shape );

    /// <summary>
    /// What is painted for <paramref name="source"/>, which its preview shows as <paramref name="shown"/>: that, or the cover standing in for
    /// it when it is a redaction that failed.
    /// </summary>
    internal Shape? Covered( Shape source, Shape? shown, ShapePreviewVisual? preview = null )
    {
        if ( _setAside.Count == 0 && _previews.Count == 0 || shown is null || !RedactionKind.Hides( shown ) )
        {
            return shown;
        }

        return IsSetAside( source ) || IsSetAside( shown ) || HasFailedPreview( source, preview ) ? CoverOf( ( RedactionShape ) shown ) : shown;
    }

    /// <summary>
    /// Keeps an error with the preview that shows <paramref name="source"/> as <paramref name="shown"/>, or without a preview with the shape,
    /// and tells of it. Returns whether something else is now painted for the shape: what was saved, or a redaction's cover.
    /// </summary>
    internal bool TryReplace( Shape source, Shape? shown, ShapePreviewVisual? preview, Exception error )
    {
        if ( _covers.TryGetValue( source.Id, out var known ) && ReferenceEquals( known.Cover, shown ) )
        {
            onFailure!( source.Id, error );

            return false;
        }

        if ( preview is not null )
        {
            KeepPreview( source, preview, error );

            return true;
        }

        var replaced = RedactionKind.Hides( source ) && !IsSetAside( source );
        _setAside[source.Id] = source;
        onFailure!( source.Id, error );

        return replaced;
    }

    internal void KeepPreview( Shape shape, ShapePreviewVisual preview, Exception error )
    {
        _previews[shape.Id] = (shape, preview);
        (onPreviewFailure ?? onFailure)!( shape.Id, error );
    }

    /// <summary>Keeps the failures of the shapes still shown, and lets go of the rest.</summary>
    internal void Retain( HashSet<ShapeId> ids )
    {
        Retain( _setAside, ids );
        Retain( _previews, ids );
        Retain( _covers, ids );
    }

    private static void Retain<T>( Dictionary<ShapeId, T> kept, HashSet<ShapeId> ids )
    {
        foreach ( var removed in kept
                     .Keys.Where( id => !ids.Contains( id ) )
                     .ToArray( ) )
        {
            kept.Remove( removed );
        }
    }

    private bool IsSetAside( Shape shape ) => _setAside.TryGetValue( shape.Id, out var failed ) && ReferenceEquals( failed, shape );

    private bool HasFailedPreview( Shape shape, ShapePreviewVisual? preview ) =>
        _previews.TryGetValue( shape.Id, out var failed ) && ReferenceEquals( failed.Source, shape ) && ReferenceEquals( failed.Preview, preview );

    /// <summary>The cover for a redaction, the same object for as long as the redaction is.</summary>
    private RedactionShape CoverOf( RedactionShape redaction )
    {
        if ( _covers.TryGetValue( redaction.Id, out var known ) && ReferenceEquals( known.Of, redaction ) )
        {
            return known.Cover;
        }

        var cover = HasArea( redaction ) ? redaction : OverThePage( redaction );
        cover = cover with { Mode = RedactionMode.Secure };
        _covers[redaction.Id] = (redaction, cover);

        return cover;
    }

    private static bool HasArea( RedactionShape redaction )
    {
        try
        {
            RedactionKind.WorldArea( redaction );

            return true;
        }
        catch ( ArgumentException )
        {
            return false;
        }
    }

    private static RedactionShape OverThePage( RedactionShape redaction ) => redaction with
    {
        Placement = new( new( -PageReach, -PageReach ), 0 ),
        Area = new( RedactionAreaKind.Rectangle, new( 2 * PageReach, 2 * PageReach ) )
    };

    private static bool IsOutOfMemory( Exception error ) => error is OutOfMemoryException ||
                                                            error is AggregateException aggregate && aggregate.InnerExceptions.Any( IsOutOfMemory );
}
