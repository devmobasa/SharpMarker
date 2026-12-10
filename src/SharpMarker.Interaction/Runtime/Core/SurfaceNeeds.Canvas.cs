using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Boards;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Notices;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Host;

namespace SharpMarker.Interaction.Runtime.Core;

internal interface IToolPreviewContext : ISessionRead
{
    bool StickyNoteArmed { get; }

    Rgba NextNoteColor { get; }
}

internal interface IRecognitionChipContext : ISceneRead, ISessionRead, IShapeGeometry, IInteractionClock, IInteractionText
{
    bool MotionReduced { get; }

    string UndoHint { get; }
}

/// <summary>The canvas's pointer input, tool admission and menus.</summary>
internal interface ICanvasPointerInput
{
    Outcome? HandleForwardedShortcut( KeyEvent key );

    bool CanStartTourTap( KeyEvent key );

    bool IsTourOnBackgroundStep { get; }

    Outcome ContinueTourFromSpace( KeyEvent key );

    bool ContextMenu { get; }

    void ReportEditFailure( Exception error );

    void Drew( long timestamp );

    bool TabHeld { get; }

    EraserMode EraserMode { get; }

    bool Typing { get; }

    bool CaptureEnabled { get; }

    bool SpaceHeld { get; }

    bool AdmitNewShapes( int count );

    bool CanAdmitNewShapes( int count );

    Outcome BeginText( Point2 point );

    /// <summary>Finishes and keeps text being typed into a shape already on the page; nothing for a new draft or while nothing is typed.</summary>
    Outcome FinishPlacedText( );

    Outcome OpenContextAt( Point2 position, bool onObject );

    Outcome OpenRadialMenu( Point2 at, bool flick );
}

/// <summary>The view changes the canvas's wheel, pan and board move make.</summary>
internal interface ICanvasViewEdits
{
    Outcome HandleViewGesture( ViewGestureEvent input );

    Outcome HandleTouchTap( TouchTap input );

    Outcome ResetZoom( );

    void NoteZoomUse( );

    void NoteFingerStroke( );

    Outcome RequestBackgroundForWheel( Viewport before );

    void SetViewport( Viewport viewport );

    bool BoardMovable { get; }

    Outcome MoveBoard( Vector2 delta );

    void BeginViewPan( );

    void SettleView( );
}

/// <summary>The canvas's Escape handling and operation cancellation.</summary>
internal interface ICanvasExit
{
    bool DrawingInPassthrough { get; }

    bool IsRecording { get; }

    /// <summary>The key pressed before this one was an Escape, less than 400 ms earlier.</summary>
    bool FollowsEscape( KeyEvent input );

    bool FreezeHeldByUser { get; }

    bool IsBusy( OperationSlot slot );

    bool IsHeld( OperationHold hold );

    Outcome CancelCapture( string reason );

    Outcome CancelExport( );

    Outcome CancelPendingRedactions( );

    bool HasShortcut( KeyEvent key );
}

/// <summary>The scene and input ownership used by the canvas's presentation.</summary>
internal interface ICanvasPresentation
{
    Backdrop Backdrop { get; }

    Backdrop ShownBackdrop { get; }

    Scene ShownScene { get; }

    ScenePreview? Overlay { get; }

    PresentationConfig PresentationConfig { get; }

    float SpotlightMagnification { get; }

    Outcome AdjustSpotlight( float steps );

    Outcome? StepHighlightRadius( int steps );

    SurfaceId? PointerOwner { get; }

    SurfaceId? Captured { get; }

    bool Modal { get; }

    bool ToolLocked { get; }

    bool PassingThrough { get; }

    bool HasSurfaceWith( SurfaceTraits traits );
}

/// <summary>The canvas's tool settings and the feedback it draws.</summary>
internal interface ICanvasToolFeedback
{
    DrawingConfig Drawing { get; }

    /// <summary>The drag guards shared by the badge and wheel, independent of badge visibility.</summary>
    bool CanOfferDragToolHint( Modifiers mods );

    bool ShapeRecognitionFeedback { get; }

    bool ShowToolPreview { get; }

    bool ChromeHidesToolPreview { get; }

    NoticeKind NoticeKind { get; }

    Outcome CommitRedaction( RedactionShape shape );

    Outcome SetDefaultProperty( string id, PropertyValue value );

    void SetTool( Tool tool );
}

/// <summary>The canvas's own needs and those it passes to its gestures and retained feedback.</summary>
internal interface ICanvasContext : IDrawShapeContext, IDrawStampContext, IDrawPolygonContext, IDrawStrokeContext, IEraseContext, IPixelEraseContext,
    ISelectionGesturesContext, IFreeformPolygonContext, IToolPreviewContext, IRecognitionChipContext, ICanvasPointerInput, ICanvasViewEdits,
    ICanvasExit, ICanvasPresentation, ICanvasToolFeedback
{
}
