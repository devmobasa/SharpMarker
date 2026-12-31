using System.Collections.Immutable;
using SkiaSharp;
using Wayscriber.Domain;
using Wayscriber.Domain.Kinds;
using Wayscriber.Interaction.Canvas;
using Wayscriber.Interaction.Runtime.Core;

namespace Wayscriber.Rendering.Painters;

/// <summary>
/// The redactions of the document its owner paints, where its preview shows them, and how far down the document the painter is. Halos and
/// filters ask it what a redaction shows at a point, so that they never read what one hides.
/// </summary>
internal sealed class RedactionCovers( ShapePainter painter )
{
    private ImmutableArray<DisplayNode> _nodes = [];

    private ShapePreviewVisual? _preview;

    /// <summary>The redactions that the last change of document added, removed, moved or changed, as they were and as they are.</summary>
    private RedactionLayer[] _changed = [];

    /// <summary>The redactions of the document shown last; the same object for as long as they stay the same.</summary>
    internal RedactionStack Stack { get; private set; } = RedactionStack.Empty;

    /// <summary>
    /// How many of the document's shapes lie below the one being painted. Between documents that is all of them, as what is painted then, such
    /// as the ink being drawn, lies on top.
    /// </summary>
    internal int Below { get; set; }

    internal static bool IsRedaction( DisplayNode node ) => node.Payload is RedactionShape;

    internal static bool IsRedaction( Shape shape ) => shape is RedactionShape;

    /// <summary>Takes the redactions of a document about to be painted, and says whether they differ from those of the one before.</summary>
    internal bool Show( DocumentVisual document )
    {
        Below = document.Nodes.Length;
        _changed = [];
        if ( document.Nodes == _nodes && document.Preview == _preview )
        {
            return false;
        }

        _nodes = document.Nodes;
        _preview = document.Preview;
        var shown = StackOf( document );
        if ( shown.Matches( Stack ) )
        {
            return false;
        }

        _changed = [.. Missing( Stack, shown ), .. Missing( shown, Stack )];
        Stack = shown;

        return true;
    }

    /// <summary>Lets go of the document shown last.</summary>
    internal void Forget( )
    {
        _nodes = [];
        _preview = null;
        _changed = [];
        Stack = RedactionStack.Empty;
        Below = 0;
    }

    /// <summary>
    /// The place of the first shape that looks at what the last change of redactions touched: a filter, or ink whose halo is decided by what is
    /// beside it. It paints differently there, although it has not changed itself.
    /// </summary>
    internal int FirstTouched( DocumentVisual document )
    {
        var halos = painter.Colors is { Rimmed: true, RimmedEverywhere: false };
        for ( var index = 0; _changed.Length > 0 && index < document.Nodes.Length; index++ )
        {
            var shape = ( Shape ) document.Nodes[index].Payload;
            if ( (halos || ShapePainter.DependsOnBelow( shape )) && painter.PreviewBounds( shape, document.Preview ) is { } bounds && IsChanged( bounds ) )
            {
                return index;
            }
        }

        return document.Nodes.Length;
    }

    /// <summary>
    /// Whether something drawn on top of the document, which paints within <paramref name="painted"/>, may have another halo since the last change
    /// of redactions, as ink being drawn does beside one that came or went, although it has not changed itself.
    /// </summary>
    internal bool Touches( DisplayNode node, Rect2 painted ) => node.Space == NodeSpace.World && painter.LooksBeneath && IsChanged( painted );

    /// <summary>
    /// The ground beneath a shape that paints and looks around itself within <paramref name="area"/>, with the redactions there. Without any,
    /// it is the ground itself, so what was found over it stays when a redaction elsewhere changes.
    /// </summary>
    internal HaloGround Over( HaloGround ground, Rect2 area )
    {
        foreach ( var layer in Stack.Layers )
        {
            if ( (layer.Index < Below || layer.Hides) && layer.Reach.Intersect( area ) is not null )
            {
                return ground with { Redactions = Stack, Below = Below };
            }
        }

        return ground;
    }

    /// <summary>The ground beneath what is drawn on top of the document, wherever it goes.</summary>
    internal HaloGround Over( HaloGround ground ) => Stack.IsEmpty ? ground : ground with { Redactions = Stack, Below = _nodes.Length };

    /// <summary>The redactions, when one above the shape being painted hides content, which a filter fills in what it samples; else none.</summary>
    internal RedactionStack? HidingAbove
    {
        get
        {
            foreach ( var layer in Stack.Layers )
            {
                if ( IsHidingAbove( layer ) )
                {
                    return Stack;
                }
            }

            return null;
        }
    }

    /// <summary>
    /// Fills the areas of the redactions above the shape being painted that hide content, and <paramref name="margin"/> around each, on a canvas in
    /// the scene's coordinates.
    /// </summary>
    internal void FillAbove( SKCanvas canvas, float margin )
    {
        foreach ( var layer in Stack.Layers )
        {
            if ( IsHidingAbove( layer ) )
            {
                Fill( canvas, layer.Shape, margin );
            }
        }
    }

    private bool IsHidingAbove( RedactionLayer layer ) => layer.Index > Below && layer.Hides;

    private static void Fill( SKCanvas canvas, RedactionShape shape, float margin )
    {
        var local = RedactionKind.LocalArea( shape );
        var placed = shape.Placement.Transform( local );
        var area = RenderPrimitives.Rect( local.Inflate( margin ) );
        using var scope = new CanvasScope( canvas );
        canvas.Concat( new SKMatrix( placed.M11, placed.M21, placed.Dx, placed.M12, placed.M22, placed.Dy, 0, 0, 1 ) );
        using var paint = new SKPaint { Color = RenderPrimitives.Color( RedactionKind.Fill( shape.Mode ) ?? RedactionKind.SecureFill ), IsAntialias = true };
        if ( shape.Area.Kind == RedactionAreaKind.Ellipse )
        {
            canvas.DrawOval( area, paint );
        }
        else
        {
            canvas.DrawRect( area, paint );
        }
    }

    private RedactionStack StackOf( DocumentVisual document )
    {
        ImmutableArray<RedactionLayer>.Builder? layers = null;
        for ( var index = 0; index < document.Nodes.Length; index++ )
        {
            if ( document.Nodes[index].Payload is RedactionShape redaction && Shown( redaction, document.Preview ) is { } shown )
            {
                layers ??= ImmutableArray.CreateBuilder<RedactionLayer>( );
                layers.Add( new( index, shown, RedactionKind.WorldArea( shown ) ) );
            }
        }

        return layers is null ? RedactionStack.Empty : RedactionStack.Of( layers.ToImmutable( ) );
    }

    /// <summary>A redaction as the preview shows it, and where it shows it; none for one being erased.</summary>
    private RedactionShape? Shown( RedactionShape redaction, ShapePreviewVisual? preview )
    {
        // Working out its bounds first replaces a redaction that has none by its cover.
        if ( painter.PreviewBounds( redaction, preview ) is null || painter.PreviewShape( redaction, preview ) is not RedactionShape shown )
        {
            return null;
        }

        if ( preview is MoveVisual move && move.Targets.Contains( redaction.Id ) )
        {
            return shown with { Placement = shown.Placement with { Origin = shown.Placement.Origin + move.Offset } };
        }

        return shown;
    }

    private bool IsChanged( Rect2 bounds )
    {
        foreach ( var layer in _changed )
        {
            if ( layer.Reach.Intersect( bounds ) is not null )
            {
                return true;
            }
        }

        return false;
    }

    private static IEnumerable<RedactionLayer> Missing( RedactionStack from, RedactionStack other ) =>
        from.Layers.Where( layer => !other.Layers.Any( layer.Matches ) );
}
