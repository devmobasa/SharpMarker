using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Presentation;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Canvas;

internal sealed partial class CanvasSurface
{
    public bool Contains( Point2 point ) => new Rect2( 0, 0, State.Viewport.Size.Width, State.Viewport.Size.Height ).Contains( point );

    /// <summary>The middle button pans while zoomed; at 100% its press opens the radial menu, which takes the release.</summary>
    public Claim ClaimPointer( Point2 point, MouseButton? button ) =>
        button is MouseButton.Left || button is MouseButton.Middle && State.Viewport.Zoom > 1 ? Claim.Capture : Claim.Consume;

    public Outcome Handle( InputEvent input ) => input switch
    {
        ViewGestureEvent gesture => _app.HandleViewGesture( gesture ),
        TouchTap tap => _app.HandleTouchTap( tap ),
        PointerButton button => Button( button ),
        PointerMoved motion => Move( motion ),
        Scrolled scroll => Scroll( scroll ),
        KeyEvent key => Key( key ),
        KeyHoldCanceled { Key: KeyCode.Space } when _spaceClaim != SpaceClaim.None => ReleaseSpace( ),
        InteractionCanceled { Reason: InteractionCanceled.Retracted } => RetractPress( ),
        InteractionCanceled => Cancel( ),
        FocusChanged { Gained: false } => LostFocus( ),
        Tick tick => Tick( tick.Timestamp ),
        _ => Outcome.Ignored
    };

    /// <summary>Abandons only the press's preview and pointing ink; selection, editors and polygon drafts keep their state.</summary>
    internal Outcome RetractPress( )
    {
        var gesture = Gesture;
        if ( gesture is not null && !IsRetractableSession( gesture ) )
        {
            // Safety net for a misclassified press: capture has gone, so an unexpected session must not keep running.
            return Cancel( );
        }

        gesture?.Cancel( );
        Presentation.RetractPress( );
        _pointer = _pointer.After( CanvasGestureEvent.Canceled );

        return Outcome.Consumed;
    }

    private static bool IsRetractableSession( IEditSession gesture ) => gesture is
        DrawStrokeSession or DrawShapeSession or DrawStampSession or DrawPolygonSession or EraseSession or PixelEraseSession;

    private Outcome CommitRecognition( IEditSession gesture, EditResult<Scene>? result )
    {
        if ( result?.Success == true && gesture is DrawShapeSession { Redaction: { } redaction } )
        {
            return _app.CommitRedaction( redaction );
        }

        var warnLocks = gesture is MoveSession || gesture is ResizeSession { WarnSkippedLocks: true };
        var published = false;
        var outcome = result is null ? Outcome.Consumed : _app.Apply( result, gesture.Label, out published, warnLocks, gesture.Intent );
        if ( published && gesture is DrawStrokeSession )
        {
            _app.NoteFingerStroke( );
        }

        if ( published && gesture is DrawStrokeSession { Recognized: { } recognized } )
        {
            var replacement = SceneEdits.Replace( State.Scene, [recognized] );
            outcome = outcome.Combine( _app.Apply( replacement, "Recognise shape", out var replaced ) );
            if ( replaced && State.ShapeRecognitionFeedback )
            {
                _recognitionChip = new( State, recognized );
            }
        }

        return outcome;
    }

    private static bool IsOutOfMemory( Exception error ) => error is OutOfMemoryException ||
                                                            error is AggregateException aggregate && aggregate.InnerExceptions.Any( IsOutOfMemory );

    private bool RefuseDesktopRedaction( PointerButton input, Tool tool )
    {
        if ( input is not { Button: MouseButton.Left, Pressed: true } || !WouldRefuseDesktopRedaction( tool ) )
        {
            return false;
        }

        State.Tell( _app.UiText.Canvas.DesktopCaptureDisabledUseSecure );

        return true;
    }

    private Outcome Button( PointerButton input )
    {
        ClaimSpaceForPointer( input.Pressed );

        if ( HeldButton is { } held )
        {
            if ( input.Button != held || input.Pressed )
            {
                return Outcome.Consumed;
            }

            return FinishGesture( input with { Button = MouseButton.Left }, held );
        }

        if ( Presentation.Mode == PresentationMode.Highlight && input is { Button: MouseButton.Left, Pressed: true } )
        {
            return BoardButton( input ) ?? PointOnly( input, ink: false, forceClick: true );
        }

        if ( LockedPress( input ) is { } pointed )
        {
            return pointed;
        }

        var binding = ResolveBinding( input.Button, input.Mods );
        if ( input.Button != MouseButton.Left && binding.Tool != Config.DragTool.Default )
        {
            if ( !input.Pressed || HasGesture )
            {
                return Outcome.Consumed;
            }

            return BeginMappedDrag( input, binding );
        }

        if ( input is { Button: MouseButton.Right, Pressed: true } )
        {
            return RightPress( input );
        }

        if ( input.Button == MouseButton.Middle )
        {
            return MiddleButton( input );
        }

        if ( input.Button != MouseButton.Left )
        {
            return Outcome.Consumed;
        }

        var result = DrawButton( input, ResolveLeftTool( input.Mods, binding.Tool ), BindingColor( binding ), true );
        _pointer = _pointer.After( CanvasGestureEvent.Bound( input.Button ) );

        return result;
    }

    private Outcome DrawButton( PointerButton input, Tool resolvedTool, Rgba? color, bool primary )
    {
        if ( RefuseDesktopRedaction( input, resolvedTool ) )
        {
            return Outcome.Consumed;
        }

        if ( primary && BoardButton( input ) is { } board )
        {
            return board;
        }

        if ( !input.Pressed )
        {
            return FinishGesture( input );
        }

        if ( State.Cropping )
        {
            State.Tell( _app.UiText.Canvas.FinishCroppingWithEnterOrCancelWithEscape );

            return Outcome.Consumed;
        }

        if ( RefuseNewDrawing( resolvedTool, input.Mods, primary ) )
        {
            return Outcome.Consumed;
        }

        Drew( input.Timestamp, resolvedTool );

        // Every press on the document notes its tool first, a freeform polygon's too, so chrome keeps as far from it as that tool draws.
        PressTool = resolvedTool;
        if ( EndsQuickSelection( resolvedTool ) )
        {
            _app.Select( [] );
        }

        if ( primary && CanAddFreeformPoint( input.Mods, resolvedTool ) && PolygonPress( input ) is { } polygon )
        {
            return polygon;
        }

        if ( HasGesture )
        {
            return Outcome.Consumed;
        }

        var point = State.Viewport.ToScene( input.Position );
        if ( primary && Presentation.Mode != PresentationMode.None )
        {
            return PointOnly( input, ink: true );
        }

        var tool = PressTool.Value;
        if ( tool is not (Tool.Select or Tool.Eraser) )
        {
            Presentation.Press( input.Position, input.Timestamp );
        }

        return BeginToolGesture( input, tool, point, color );
    }

    /// <summary>
    /// Presenter mode's locked Laser lets every canvas press only point, whatever its button or mapping: the left one leaves the Laser's ink,
    /// as Wayscriber's lock allows, any other only a click highlight, so neither the radial menu nor the canvas menu opens. Moving the view
    /// stays, routed straight to it, and releases pass, so whatever began before the lock still ends.
    /// </summary>
    private Outcome? LockedPress( PointerButton input )
    {
        if ( !State.ToolLocked || !input.Pressed )
        {
            return null;
        }

        if ( LockedViewMove( input ) is { } moved )
        {
            return moved;
        }

        Drew( input.Timestamp, null );

        return PointOnly( input, ink: input.Button == MouseButton.Left );
    }

    /// <summary>
    /// The view moves the lock leaves, started as they would be: a middle drag that pans while zoomed, never one mapped to a tool, and Space
    /// with a drag that moves a board. Null when the press would not pan, so it only points.
    /// </summary>
    private Outcome? LockedViewMove( PointerButton input )
    {
        if ( input.Button == MouseButton.Middle )
        {
            return IsMiddlePan( input ) ? MiddleButton( input ) : null;
        }

        return input.Button == MouseButton.Left ? BoardButton( input ) : null;
    }

    private bool IsMiddlePan( PointerButton input ) =>
        State.Viewport is { Zoom: > 1, Locked: false } && ResolveBinding( input.Button, input.Mods ).Tool == Config.DragTool.Default;

    /// <summary>
    /// A presentation press draws nothing in the document. Highlight forces its ring, and the Laser can start fading ink.
    /// </summary>
    private Outcome PointOnly( PointerButton input, bool ink, bool forceClick = false )
    {
        Presentation.Press( input.Position, input.Timestamp, ink, forceClick );

        return Outcome.Consumed;
    }

    /// <summary>The release that ends the edit under way, or a left release with none; <paramref name="held"/> names the button an edit held.</summary>
    private Outcome FinishGesture( PointerButton input, MouseButton? held = null )
    {
        var gesture = Gesture;
        _pointer = _pointer.After( CanvasGestureEvent.Released( held ?? input.Button ) );
        if ( gesture is null )
        {
            Presentation.Release( input.Timestamp );

            return Outcome.Consumed.Combine( ReleaseSelectPress( input, edited: false ) );
        }

        Drew( input.Timestamp, PressTool );
        EditResult<Scene>? result;
        Outcome outcome;
        try
        {
            gesture.Update( input );
            result = gesture.Commit( );
            outcome = CommitRecognition( gesture, result );
        }
        catch ( Exception error ) when ( !IsOutOfMemory( error ) )
        {
            _selection.CancelPress( );
            _app.ReportEditFailure( error );
            State.Tell( _app.UiText.Canvas.EditNotCommittedPageUnchanged );

            return Outcome.Consumed;
        }
        finally
        {
            State.ReleasePreview( gesture );
        }

        // A double click opens its object once the move it began has settled and left nothing to preview.
        return outcome.Combine( ReleaseSelectPress( input, edited: result is not null ) );
    }

    /// <summary>
    /// The release of a select press, an Alt+click's too, tells a click on an object from a drag: by how far the pointer went, and by whether
    /// the press edited the drawing, never by the edit alone, as a drag back to where it began leaves none.
    /// </summary>
    private Outcome ReleaseSelectPress( PointerButton input, bool edited ) =>
        PressTool == Tool.Select ? _selection.Release( input.Position, edited ) : Outcome.Ignored;

    /// <summary>An edit a press began takes the pointer; the press binds its button once it returns.</summary>
    private void Begin( IEditSession? session )
    {
        if ( session is not null )
        {
            _pointer = _pointer.After( CanvasGestureEvent.Began( session ) );
        }
    }

    private Outcome BeginToolGesture( PointerButton input, Tool tool, Point2 point, Rgba? color )
    {
        if ( tool == Tool.Select )
        {
            IEditSession? begun = null;
            var pressed = _selection.Press( input, point, ref begun );
            Begin( begun );

            return pressed;
        }

        if ( tool == Tool.Text )
        {
            return _app.BeginText( point );
        }

        if ( tool == Tool.Callout )
        {
            var style = GestureStyle( Tool.Callout, color );
            var result = SceneEdits.PlaceCallout( State.Scene, point, style );

            // As with every drawing tool, the callout placed is not selected, so a colour picked next is the next callout's.
            return _app.Apply( result, "Callout", intent: PublicationIntent.AdmittedContent );
        }

        var context = new ToolContext( input.Mods, GestureStyle( tool, color ), input.Pressure );
        if ( _tools.TryGetValue( tool, out var definition ) && definition.ClaimPress( point, input.Button, context ) != Claim.None )
        {
            var begun = definition.BeginGesture( point, input.Button, context );
            Begin( begun );
            begun?.Update( new PointerMoved( input.Timestamp, input.Position, PointerButtons.Left, input.Mods ) { Pressure = input.Pressure } );
        }

        return Outcome.Consumed;
    }

    /// <summary>
    /// Whether a press with a drawing tool ends the selection an Alt+click made with it, so that what follows draws and styles the next
    /// drawing, as Wayscriber's drawing ends its selection. The Select tool's selection, and a press while a gesture runs, keep it.
    /// </summary>
    private bool EndsQuickSelection( Tool pressed ) => pressed != Tool.Select &&
                                                       State.Session.Tools.CurrentTool != Tool.Select &&
                                                       !HasGesture &&
                                                       !State.Selection.IsEmpty;

    /// <summary>
    /// A press or a stroke's end with a drawing tool counts as drawing, which the toolbar's idle fade waits four seconds after; an Alt+click
    /// that selects with a drawing tool does not.
    /// </summary>
    private void Drew( long timestamp, Tool? pressed )
    {
        if ( State.Session.Tools.CurrentTool != Tool.Select && pressed != Tool.Select )
        {
            State.Drew( timestamp );
        }
    }

    /// <summary>
    /// At 100% the middle press opens the radial menu there, as Wayscriber's, and a flick before its release picks from it; while
    /// zoomed it pans the zoom.
    /// </summary>
    private Outcome MiddleButton( PointerButton input )
    {
        if ( _pointer is CanvasGesture.BoardMove )
        {
            // A board being moved keeps its drag; the middle button changes nothing until it ends.
            return Outcome.Consumed;
        }

        if ( input.Pressed && State.Viewport.Zoom <= 1 && !HasGesture && !_app.Typing && !State.IsHeld( OperationHold.Document ) )
        {
            return _app.OpenRadialMenu( input.Position, flick: true );
        }

        var pan = input.Pressed && State.Viewport is { Locked: false, Zoom: > 1 };
        _pointer = _pointer.After( pan ? CanvasGestureEvent.PanBegan( input.Position ) : CanvasGestureEvent.PanEnded );
        if ( _pointer is CanvasGesture.Pan )
        {
            State.BeginViewPan( );
        }
        else
        {
            State.SettleView( );
        }

        return Outcome.Consumed;
    }

    /// <summary>With Space held over a board, the press moves the board instead of drawing, until its release.</summary>
    private Outcome? BoardButton( PointerButton input )
    {
        if ( _pointer is CanvasGesture.BoardMove )
        {
            // Only the release ends the board's move; another press meanwhile changes nothing.
            if ( !input.Pressed )
            {
                _pointer = _pointer.After( CanvasGestureEvent.Released( input.Button ) );
                State.SettleView( );
            }

            return Outcome.Consumed;
        }

        if ( input.Pressed && WouldMoveBoard( ) && !HasGesture )
        {
            _pointer = _pointer.After( CanvasGestureEvent.BoardMoveBegan( input.Position ) );
            State.BeginViewPan( );

            return Outcome.Consumed;
        }

        return null;
    }

    private Outcome RightPress( PointerButton input )
    {
        if ( HasGesture || _app.Typing || State.IsHeld( OperationHold.Document ) || !State.ContextMenu )
        {
            return Outcome.Consumed;
        }

        if ( State.Viewport.Size is { Width: < 160 } or { Height: < 124 } )
        {
            State.Tell( _app.UiText.Canvas.WindowTooSmallForTheMenu );

            return Outcome.Consumed;
        }

        var hit = _selection.TopShapeAt( State.Viewport.ToScene( input.Position ) );
        if ( hit is not null )
        {
            // An object that is already selected keeps the selection, as a primary press does; any other object becomes the selection.
            _app.SetTool( Tool.Select );
            _app.Select( State.Selection.Contains( hit.Id ) ? State.Selection : [hit.Id], hit.Id );
        }

        return _app.OpenContextAt( input.Position, hit is not null );
    }



    private Outcome Move( PointerMoved input )
    {
        var hadBrush = _brush is not null;
        _brush = Gesture is not null || _app.PointerOwner?.Value is null or SurfaceNames.Canvas ? input.Position : null;
        _lastPointer = input.Position;
        _selection.Track( input.Position );
        _polygonDraft?.Move( input.Position );
        if ( _pointer is CanvasGesture.Pan pan )
        {
            State.SetViewport( State.Viewport.PanBy( input.Position - pan.Last ) );
            _pointer = _pointer.After( CanvasGestureEvent.Moved( input.Position ) );

            return Outcome.Consumed;
        }

        if ( _pointer is CanvasGesture.BoardMove board )
        {
            var moved = _app.MoveBoard( input.Position - board.Last );
            _pointer = _pointer.After( CanvasGestureEvent.Moved( input.Position ) );

            return moved.Combine( Outcome.Consumed );
        }

        if ( Gesture is { } gesture )
        {
            return gesture.Update( input );
        }

        if ( _app.PointerOwner?.Value is null or SurfaceNames.Canvas )
        {
            Presentation.Move( input.Position );
        }

        var movesPreview = (hadBrush || _brush is not null) && (ShowsToolPreview( ) || ShowsPixelBrush( ));
        return input.Held != PointerButtons.None || movesPreview || Presentation.Shown || _polygonDraft is { Stale: false }
            ? Outcome.Consumed
            : Outcome.ConsumedWithoutFrame;
    }
}
