using System.Collections.Immutable;
using Wayscriber.Domain;
using Wayscriber.Domain.Kinds;
using Wayscriber.Interaction.Runtime.Core;

namespace Wayscriber.Interaction.Replay;

/// <summary>The drawings a replay shows, shared by Replay drawing and its export so they can never disagree.</summary>
public static class ReplayFrames
{
    /// <summary>
    /// The drawing before the first step the history holds, then after each step that changed it. They show on the scene's background as it is now, and a
    /// step that only changed the background is left out: no frame flashes another board or uncovers the desktop behind a freeze. A mark on such a step
    /// stands on the frame before it, which shows the same drawing.
    /// </summary>
    internal static ReplayTimeline Of( SceneHistory history, Background background, ShapeKindRegistry kinds )
    {
        var frames = ImmutableArray.CreateBuilder<Scene>( );
        var times = ImmutableArray.CreateBuilder<DateTimeOffset?>( );
        int? start = null;
        int? end = null;
        foreach ( var step in history.Undo )
        {
            if ( frames.Count == 0 )
            {
                frames.Add( step.Before with { Background = background } );
                times.Add( null );
            }

            if ( !SameDrawing( frames[^1].Shapes, step.After.Shapes, kinds ) )
            {
                frames.Add( step.After with { Background = background } );
                times.Add( step.At );
            }

            start = step.MarksStart ? frames.Count - 1 : start;
            end = step.MarksEnd ? frames.Count - 1 : end;
        }

        return new( frames.ToImmutable( ), times.ToImmutable( ), start, end );
    }

    /// <summary>
    /// A board's pages one after the other, each on its own background. A page drawn on with no history left still shows, as a frame of its own. A range
    /// between marks runs from the first start to the last end.
    /// </summary>
    internal static ReplayTimeline OfBoard( Session session, BoardId board, ShapeKindRegistry kinds )
    {
        var frames = ImmutableArray.CreateBuilder<Scene>( );
        var times = ImmutableArray.CreateBuilder<DateTimeOffset?>( );
        var starts = ImmutableArray.CreateBuilder<int>( );
        int? start = null;
        int? end = null;
        foreach ( var page in session.Document.PagesOf( board ) )
        {
            var part = OfPage( session.Histories[page.Id], page, kinds );
            if ( part.Frames.IsEmpty )
            {
                continue;
            }

            if ( frames.Count > 0 )
            {
                starts.Add( frames.Count );
            }

            start ??= frames.Count + part.MarkStart;
            end = frames.Count + part.MarkEnd ?? end;
            frames.AddRange( part.Frames );
            times.AddRange( part.Times );
        }

        return new( frames.ToImmutable( ), times.ToImmutable( ), start, end ) { PageStarts = starts.ToImmutable( ) };
    }

    private static ReplayTimeline OfPage( SceneHistory history, Scene page, ShapeKindRegistry kinds )
    {
        var part = Of( history, page.Background, kinds );
        if ( part.Frames.IsEmpty && !page.Shapes.IsEmpty )
        {
            return new( [page], [null], null, null );
        }

        return part;
    }

    /// <summary>
    /// Prepares a step once so every intermediate frame along it is produced by <see cref="ReplayStep.At"/> without rebuilding
    /// shape maps or re-checking redaction order.
    /// </summary>
    public static ReplayStep Prepare( Scene before, Scene after )
    {
        if ( before.Id != after.Id || IsAnyUncovered( before.Shapes, after.Shapes ) )
        {
            return new( before, [], [] );
        }

        var known = new Dictionary<ShapeId, Shape>( before.Shapes.Length );
        foreach ( var shape in before.Shapes )
        {
            known[shape.Id] = shape;
        }

        var template = ImmutableArray.CreateBuilder<Shape>( after.Shapes.Length );
        var growing = ImmutableArray.CreateBuilder<(int Index, Shape Added)>( );
        foreach ( var shape in after.Shapes )
        {
            if ( known.TryGetValue( shape.Id, out var kept ) )
            {
                template.Add( kept );
            }
            else if ( ShapeReveal.Part( shape, 1 ) is { } )
            {
                growing.Add( (template.Count, shape) );
                template.Add( shape );
            }
        }

        if ( growing.Count == 0 )
        {
            return new( before, [], [] );
        }

        return new( before, template.ToImmutable( ), growing.ToImmutable( ) );
    }

    /// <summary>
    /// The drawing <paramref name="share"/> of the way through a step: the shapes that were there, and the new ones grown that far along their paths. It
    /// keeps the order of <paramref name="after"/>, so in a file a stroke growing under a redaction stays under it. With nothing to grow it is
    /// <paramref name="before"/> itself, and so it is for a step that also brings a shape out from under a redaction.
    /// </summary>
    public static Scene Between( Scene before, Scene after, float share ) => Prepare( before, after ).At( share );

    /// <summary>
    /// Whether a shape below a redaction before the step stands above it after: in the later order, the shape as it was would show over the
    /// redaction that covered it.
    /// </summary>
    private static bool IsAnyUncovered( ImmutableArray<Shape> before, ImmutableArray<Shape> after )
    {
        if ( !before.Any( RedactionKind.Hides ) )
        {
            return false;
        }

        var places = new Dictionary<ShapeId, int>( );
        for ( var place = 0; place < before.Length; place++ )
        {
            places[before[place].Id] = place;
        }

        var highest = -1;
        foreach ( var shape in after )
        {
            if ( !places.TryGetValue( shape.Id, out var place ) )
            {
                continue;
            }

            if ( RedactionKind.Hides( shape ) )
            {
                highest = Math.Max( highest, place );
            }
            else if ( place < highest )
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// The frames as they may be shown, on screen and in a file. History can hold what a later redaction hides, so nothing a redaction covers in a
    /// page's final drawing shows in any of its frames, as <see cref="ReplayCover"/> has it. The final drawing is the last of all the page's
    /// frames, not of a range: a range that ends before a redaction was drawn must not bring back what it hides.
    /// </summary>
    public static ImmutableArray<Scene> Covered( ImmutableArray<Scene> frames, ShapeKindRegistry kinds, ShapeContext context )
    {
        var covers = FinalCovers( frames, kinds, context );
        if ( covers.Values.All( cover => cover is null ) )
        {
            return frames;
        }

        return [.. frames.Select( frame => covers[frame.Id]?.Over( frame ) ?? frame )];
    }

    private static Dictionary<SceneId, ReplayCover?> FinalCovers( ImmutableArray<Scene> frames, ShapeKindRegistry kinds, ShapeContext context )
    {
        var finals = new Dictionary<SceneId, Scene>( );
        foreach ( var frame in frames )
        {
            finals[frame.Id] = frame;
        }

        return finals.ToDictionary( pair => pair.Key, pair => ReplayCover.For( pair.Value, kinds, context ) );
    }

    /// <summary>Whether two frames draw the same: the same shapes in order, as a session restored from its file has them as new copies.</summary>
    private static bool SameDrawing( ImmutableArray<Shape> before, ImmutableArray<Shape> after, ShapeKindRegistry kinds ) =>
        before == after ||
        before.Length == after.Length &&
        before
            .Zip( after )
            .All( pair => SceneEquality.ShapeEquals( pair.First, pair.Second, kinds ) );
}

/// <summary>
/// A replay step prepared once by <see cref="ReplayFrames.Prepare"/>: <see cref="At"/> produces any intermediate frame along the step without
/// rebuilding shape dictionaries or re-scanning redaction order.
/// </summary>
public sealed class ReplayStep
{
    private readonly Scene _before;

    private readonly ImmutableArray<Shape> _template;

    private readonly ImmutableArray<(int Index, Shape Added)> _growing;

    internal ReplayStep( Scene before, ImmutableArray<Shape> template, ImmutableArray<(int Index, Shape Added)> growing )
    {
        _before = before;
        _template = template;
        _growing = growing;
    }

    /// <summary>Whether the step has at least one new stroke or line that grows across it.</summary>
    public bool Grows => !_growing.IsEmpty;

    /// <summary>The drawing <paramref name="share"/> of the way through the step, or the starting scene when nothing grows.</summary>
    public Scene At( float share )
    {
        if ( _growing.IsEmpty )
        {
            return _before;
        }

        var shapes = _template.ToBuilder( );
        foreach ( var (index, added) in _growing )
        {
            shapes[index] = ShapeReveal.Part( added, share )!;
        }

        return _before with { Shapes = shapes.MoveToImmutable( ) };
    }
}
