using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Boards;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Runtime.Host;

/// <summary>Immutable read values shared by canvas/text contexts. The application state is deliberately inaccessible.</summary>
public abstract class DocumentReadContext : ISelectionHandlesContext, IStateRevisions
{
    private readonly AppState _read;

    internal DocumentReadContext( AppState read ) => _read = read;

    public Session Session => _read.Session;

    public Scene Scene => _read.Scene;

    /// <summary>What the current page shows behind its drawings.</summary>
    public Backdrop Backdrop => _read.Backdrop;

    /// <summary>What the current page is drawn over, as the board editor shows it while it is open.</summary>
    public Backdrop ShownBackdrop => _read.ShownBackdrop;

    public ImmutableArray<ShapeId> Selection => _read.Selection;

    public ShapeId? Primary => _read.Primary;

    public Shape? PrimaryShape => _read.PrimaryShape;

    public Viewport Viewport => _read.Viewport;

    public ShapeKindRegistry Kinds => _read.Kinds;

    public ShapeContext ShapeContext => _read.ShapeContext;

    public InteractionClock Clock => _read.Clock;

    /// <summary>Chrome animations snap to where they end, as <c>ui.reducedMotion</c> asks.</summary>
    public bool MotionReduced => _read.Config.Ui.MotionReduced;

    public bool HasPreview => _read.HasPreview;

    SceneIndex ISceneIndex.Index => Index;

    Shape? ISelectionHandlesContext.ResolveShape( Shape shape ) => ResolveShape( shape );

    StateRevisions IStateRevisions.Revisions => Revisions;

    internal SceneIndex Index => _read.Index;

    internal Shape? ResolveShape( Shape shape ) => _read.ResolveShape( shape );

    internal ScenePreview? Overlay => _read.Overlay;

    /// <summary>What the state revisions count now, which a retained surface keys what it built on.</summary>
    internal StateRevisions Revisions => _read.Revisions;
}
