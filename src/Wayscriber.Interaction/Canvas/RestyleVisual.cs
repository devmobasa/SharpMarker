using System.Collections.Immutable;
using Wayscriber.Domain;
using Wayscriber.Interaction.Runtime.Core;

namespace Wayscriber.Interaction.Canvas;

/// <summary>Cached replacements for a style choice, so hovering never rebuilds the retained document nodes.</summary>
public sealed record RestyleVisual( ImmutableDictionary<ShapeId, Shape> Shapes ) : ShapePreviewVisual
{
    public Shape Resolve( Shape source ) => Shapes.GetValueOrDefault( source.Id, source );
}
