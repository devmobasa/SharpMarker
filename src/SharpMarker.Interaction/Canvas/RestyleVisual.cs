using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Canvas;

/// <summary>Cached replacements for a style choice, so hovering never rebuilds the retained document nodes.</summary>
public sealed record RestyleVisual( ImmutableDictionary<ShapeId, Shape> Shapes ) : ShapePreviewVisual
{
    public Shape Resolve( Shape source ) => Shapes.GetValueOrDefault( source.Id, source );
}
