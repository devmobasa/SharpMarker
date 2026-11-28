using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Notices;

namespace SharpMarker.Interaction.Runtime.Core;

/// <summary>The viewport used to map between the screen and the document.</summary>
internal interface IViewportRead
{
    Viewport Viewport { get; }
}

/// <summary>The page a gesture starts on and the view it follows.</summary>
internal interface ISceneRead : IViewportRead
{
    Scene Scene { get; }
}

/// <summary>The shape kinds and the layout data their geometry uses.</summary>
internal interface IShapeGeometry
{
    ShapeKindRegistry Kinds { get; }

    ShapeContext ShapeContext { get; }
}

/// <summary>The session's immutable tools and document.</summary>
internal interface ISessionRead
{
    Session Session { get; }
}

/// <summary>The selected shape ids.</summary>
internal interface ISelectedShapes
{
    ImmutableArray<ShapeId> Selection { get; }
}

/// <summary>The page's shape and group lookup.</summary>
internal interface ISceneIndex
{
    SceneIndex Index { get; }
}

/// <summary>The geometry the selection's handles resolve, including a preview when requested.</summary>
internal interface ISelectionHandlesContext : IViewportRead, IShapeGeometry, ISelectedShapes, ISceneIndex
{
    Shape? ResolveShape( Shape shape );
}

/// <summary>The current interface text, read again after a language change.</summary>
internal interface IInteractionText
{
    UiText UiText { get; }
}

/// <summary>The owner-thread clock used by click sequences and animation.</summary>
internal interface IInteractionClock
{
    InteractionClock Clock { get; }
}

/// <summary>Changing the selected ids without publishing a document edit.</summary>
internal interface ISelectionEdits
{
    void Select( IEnumerable<ShapeId> ids, ShapeId? primary = null );
}

/// <summary>Publishing a canvas edit with its existing admission intent.</summary>
internal interface ICanvasEdits
{
    Outcome Apply( EditResult<Scene> result, string label, bool warnSkippedLocks = false, PublicationIntent intent = PublicationIntent.Edit );

    Outcome Apply(
        EditResult<Scene> result, string label, out bool published, bool warnSkippedLocks = false, PublicationIntent intent = PublicationIntent.Edit );
}

/// <summary>The canvas's notices, including their kind.</summary>
internal interface ICanvasNotices
{
    void Tell( string message, NoticeKind kind = NoticeKind.General );
}
