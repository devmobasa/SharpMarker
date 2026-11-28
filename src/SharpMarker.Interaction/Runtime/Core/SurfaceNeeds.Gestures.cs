using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Interaction.Boards;
using SharpMarker.Interaction.Input;

namespace SharpMarker.Interaction.Runtime.Core;

/// <summary>The page captured by a gesture and releasing only its own preview.</summary>
internal interface ISceneGestureContext : ISceneRead
{
    void ReleasePreview( object owner );
}

/// <summary>A gesture takes the shared preview with its own identity.</summary>
internal interface IGesturePreview
{
    void TakePreview( object owner, ScenePreview preview );
}

/// <summary>Whether the size badge is enabled and presentation permits it.</summary>
internal interface ISizeBadgeContext
{
    bool ShowShapeSize { get; }

    bool HidePresentation { get; }
}

/// <summary>The geometry and switch the snapping guides use.</summary>
internal interface ISmartGuidesContext : IViewportRead, IShapeGeometry
{
    bool SmartGuides { get; }
}

/// <summary>Whether an arrow end attaches to another shape.</summary>
internal interface IArrowAttachment : IShapeGeometry, IViewportRead, IHitTolerance
{
    bool ArrowsAttach { get; }
}

/// <summary>The defaults, preview and size badge shared by shape, stamp and polygon drawing.</summary>
internal interface IShapeDraftContext : ISceneGestureContext, IGesturePreview, ISessionRead, ISizeBadgeContext, IInteractionText
{
}

internal interface IDrawShapeContext : IShapeDraftContext, IShapeGeometry, IArrowAttachment
{
}

internal interface IDrawStampContext : IShapeDraftContext
{
}

internal interface IDrawPolygonContext : IShapeDraftContext
{
}

internal interface IDrawStrokeContext : ISceneGestureContext, IGesturePreview, ISessionRead, IShapeGeometry
{
    int RecognitionSensitivity { get; }

    Paper ShapePaper { get; }

    TabletConfig Tablet { get; }
}

internal interface IHitTolerance
{
    float HitTolerance { get; }
}

internal interface IEraseContext : ISceneGestureContext, IGesturePreview, IShapeGeometry, IHitTolerance
{
}

internal interface IPixelEraseContext : ISceneGestureContext, IGesturePreview, ISessionRead, IShapeGeometry
{
    EraserShape EraserShape { get; }
}

internal interface IMoveContext : ISceneGestureContext, IGesturePreview, ISelectedShapes, ISmartGuidesContext
{
}

internal interface IResizeContext : IMoveContext, IArrowAttachment
{
}

internal interface IRotateContext : ISceneGestureContext, IGesturePreview, ISelectedShapes, IShapeGeometry, ISceneIndex
{
}

internal interface IMarqueeContext : ISceneGestureContext, ISelectedShapes, ISelectionEdits, IShapeGeometry
{
}

internal interface IFreeformPolygonContext : ISceneRead, ISessionRead, IInteractionClock, IInteractionText, ICanvasEdits, ICanvasNotices
{
}

/// <summary>The selection's input and handles, and the contexts of the gestures it starts.</summary>
internal interface ISelectionGesturesContext : IResizeContext, IRotateContext, IMarqueeContext, ISelectionHandlesContext, IInteractionClock,
    ICanvasEdits, IHitTolerance
{
    long Actions { get; }

    Outcome Execute( string name, Modifiers mods = Modifiers.None );

    Outcome OpenProperties( );

    bool Cropping { get; }

    bool HasPreview { get; }

    Shape? PrimaryShape { get; }
}
