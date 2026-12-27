using System.Collections.Immutable;
using Wayscriber.Config;
using Wayscriber.Domain;
using Wayscriber.Interaction.Input;
using Wayscriber.Interaction.Names;
using Wayscriber.Interaction.Operations;
using Wayscriber.Interaction.Presentation;
using Wayscriber.Interaction.Runtime.Core;
using Wayscriber.Interaction.Runtime.Host;
using DomainTokens = global::Wayscriber.Domain;

namespace Wayscriber.Interaction.Canvas;

internal sealed partial class CanvasSurface
{
    private Outcome Key( KeyEvent input )
    {
        if ( input.Pressed && _app.HandleForwardedShortcut( input ) is { } forwarded )
        {
            return forwarded;
        }

        if ( input.Key == KeyCode.Space && SpaceKey( input ) is { } space )
        {
            return space;
        }

        if ( !input.Pressed )
        {
            return Outcome.Ignored;
        }

        if ( input.Key == KeyCode.Enter &&
             State.Selection.Length == 1 &&
             State.PrimaryShape is { } selected &&
             State
                 .Kinds.For( selected )
                 .Capabilities.HasFlag( ShapeCapabilities.Text ) )
        {
            return _app.Execute( CommandNames.EditSelectionText );
        }

        if ( _polygonDraft is not null && input.Key is KeyCode.Enter or KeyCode.Backspace )
        {
            if ( input.Key == KeyCode.Enter )
            {
                return FinishPolygonDraft( input.Timestamp );
            }

            _polygonDraft.Backspace( );
            if ( _polygonDraft.Empty )
            {
                CancelPolygonDraft( );
            }

            return Outcome.Consumed;
        }

        if ( KeyChord.IsCanvasEscape( input.Key ) )
        {
            return Escape( input );
        }

        if ( State.Viewport is { Zoom: > 1, Locked: false } && input.Key is KeyCode.ArrowLeft or KeyCode.ArrowRight or KeyCode.ArrowUp or KeyCode.ArrowDown )
        {
            var step = input.Mods.HasFlag( Modifiers.Shift ) ? 96 : 32;
            State.SetViewport( State.Viewport.PanBy( input.Key switch
            {
                KeyCode.ArrowLeft => new( step, 0 ),
                KeyCode.ArrowRight => new( -step, 0 ),
                KeyCode.ArrowUp => new( 0, step ),
                _ => new( 0, -step )
            } ) );

            return Outcome.Consumed;
        }

        return Outcome.Ignored;
    }

    /// <summary>
    /// Space can pan a board or continue the tour. A canvas press or a change to the tour step leaves only the hold, so releasing it cannot continue.
    /// Each fresh key press decides afresh; repeats and the release belong to that press.
    /// </summary>
    private Outcome? SpaceKey( KeyEvent input )
    {
        if ( input is { Pressed: true, Repeat: false } )
        {
            ClaimSpaceFor( input );
        }

        if ( _spaceClaim == SpaceClaim.None )
        {
            return null;
        }

        if ( input.Pressed )
        {
            return SpaceCursor( );
        }

        var tap = IsTourTapForCurrentCard( );
        var released = ReleaseSpace( );

        return tap ? released.Combine( _app.ContinueTourFromSpace( input ) ) : released;
    }

    // Desktop setup can give way to Ready at the same tour index when the shortcut arrives.
    private bool IsTourTapForCurrentCard( ) => _spaceClaim switch
    {
        SpaceClaim.TourTap => !_app.IsTourOnBackgroundStep,
        SpaceClaim.BackgroundTourTap => _app.IsTourOnBackgroundStep,
        _ => false
    };

    private void ClaimSpaceFor( KeyEvent input )
    {
        if ( _app.CanStartTourTap( input ) )
        {
            ClaimSpace( _app.IsTourOnBackgroundStep ? SpaceClaim.BackgroundTourTap : SpaceClaim.TourTap );
        }
        else if ( _app.BoardMovable && !_app.HasShortcut( input ) )
        {
            ClaimSpace( SpaceClaim.CanvasHold );
        }
    }

    private void ClaimSpaceForPointer( bool pressed )
    {
        if ( pressed )
        {
            CancelTourTap( );
        }
    }

    internal void CancelTourTap( )
    {
        if ( _spaceClaim is SpaceClaim.TourTap or SpaceClaim.BackgroundTourTap )
        {
            ClaimSpace( SpaceClaim.CanvasHold );
        }
    }

    /// <summary>
    /// A new Space press ends the claim on the last one, even when another surface takes it: the radial menu keeps keys while open,
    /// so a release it took or a Space shortcut it passed on never reaches the canvas, and a stale claim would move the board.
    /// </summary>
    internal void ForgetSpaceClaim( ) => ClaimSpace( SpaceClaim.None );

    private void ClaimSpace( SpaceClaim claim ) => _spaceClaim = claim;

    private Outcome ReleaseSpace( )
    {
        ForgetSpaceClaim( );
        if ( _pointer is CanvasGesture.BoardMove )
        {
            _pointer = _pointer.After( CanvasGestureEvent.SpaceReleased );
            State.SettleView( );
        }

        return SpaceCursor( );
    }

    private Outcome SpaceCursor( ) =>
        _app.PointerOwner?.Value is null or SurfaceNames.Canvas ? Outcome.With( new SetCursor( Cursor( _lastPointer ) ) ) : Outcome.Consumed;

    /// <summary>
    /// Escape closes the innermost thing still open: a gesture, a pending job, the zoom, the selection, the freeze, passthrough's drawing,
    /// then the overlay. Each press takes one step; a held Escape's repeats do nothing, so holding it never walks on through the chain,
    /// nor confirms closing.
    /// </summary>
    private Outcome Escape( KeyEvent input )
    {
        if ( input.Repeat )
        {
            return Outcome.Consumed;
        }

        if ( HasGesture )
        {
            return Cancel( );
        }

        if ( State.IsBusy( OperationSlot.Export ) )
        {
            return State.CancelExport( );
        }

        if ( State.IsBusy( OperationSlot.RedactionFreeze ) )
        {
            return State.CancelPendingRedactions( );
        }

        if ( State.FreezeHeldByUser && State.IsBusy( OperationSlot.ZoomFreeze ) )
        {
            return _app.Execute( CommandNames.ReturnToTransparent );
        }

        if ( State.Viewport.Zoom > 1 )
        {
            return _app.Execute( CommandNames.ResetZoom );
        }

        if ( !State.Selection.IsEmpty )
        {
            _app.Select( [] );

            return Outcome.Consumed;
        }

        if ( State.Viewport.Frozen is not null && State.Backdrop.IsLive )
        {
            return _app.Execute( CommandNames.ReturnToTransparent );
        }

        // Drawing in passthrough: Escape stops drawing instead of offering to close, once a popup, a gesture or the text had their turn.
        if ( State.DrawingInPassthrough )
        {
            return _app.Execute( CommandNames.PassthroughDrawToggle );
        }

        if ( State.Session.Tools.CurrentTool == Tool.Select && !State.ToolLocked )
        {
            return _app.Execute( CommandNames.EnterPenMode );
        }

        // With nothing left to close, Escape closes the overlay. An Escape less than 400 ms after another, which closed something, is
        // ignored, so a quick double press that closes a menu leaves the overlay open. A held Escape never closes it.
        if ( State.FollowsEscape( input ) )
        {
            return Outcome.Consumed;
        }

        return _app.Execute( State.IsRecording ? CommandNames.RecordScreen : CommandNames.Exit );
    }

    internal static bool IsZoomWheel( Modifiers mods ) => mods.HasFlag( Modifiers.Ctrl ) && (mods.HasFlag( Modifiers.Alt ) || !mods.HasFlag( Modifiers.Shift ));

    private Outcome Scroll( Scrolled input )
    {
        if ( input.Axis != ScrollAxis.Vertical )
        {
            return Outcome.Consumed;
        }

        // Ctrl+wheel zooms at the pointer as in Wayscriber and most canvas apps; Ctrl+Alt+wheel still does, and Ctrl+Shift+wheel stays the
        // font size. A shape drag in progress keeps its width wheel, and any other gesture keeps its view.
        if ( IsZoomWheel( input.Mods ) && !HoldsShapeDrag )
        {
            if ( HasGesture )
            {
                return Outcome.Consumed;
            }

            _app.CancelCapture( "Wheel zoom" );
            var before = State.Viewport;
            State.SetViewport( State.Viewport.ZoomAt( MathF.Pow( 1.1f, input.Steps ), input.Position ) );
            _app.NoteZoomUse( );

            if ( State.Viewport.Zoom == 1 && before.Zoom > 1 )
            {
                return _app.ResetZoom( );
            }

            return before.Zoom == 1 && State.Viewport.Zoom > 1 ? _app.RequestBackgroundForWheel( before ) : Outcome.Consumed;
        }

        // A wheel notch steps the magnification once; touchpad and high-resolution scrolling arrive in parts and step once per whole notch.
        if ( Presentation.Mode == PresentationMode.Spotlight )
        {
            _spotlightScroll += input.Steps;
            var notches = MathF.Truncate( _spotlightScroll );
            if ( notches == 0 )
            {
                return Outcome.Consumed;
            }

            _spotlightScroll -= notches;

            return _app.AdjustSpotlight( notches );
        }

        var thickness = UsesDrawingThickness( input.Mods );
        var tool = StyleTool;
        var text = !thickness && (tool == Tool.Text || input.Mods.HasFlag( Modifiers.Shift ));
        var step = input.Source is ScrollSource.Finger or ScrollSource.Continuous ? 0.6f : 1;
        if ( !thickness && input.Mods.HasFlag( Modifiers.Shift ) )
        {
            step *= MathF.Max( 0.5f, (State.Session.Tools.MaxThickness - State.Session.Tools.MinThickness) / 20 );
        }

        if ( !text && tool == Tool.Redaction )
        {
            // Redaction draws no stroke, so the wheel adjusts the strength its toolbar and status bar show, not the hidden shared width.
            return _app.SetDefaultProperty( DomainTokens.DrawingPropertyNames.Strength,
                new PropertyValue.Number( Math.Clamp( State.Session.Tools.Redaction.Strength + input.Steps * step, 1, 50 ) ) );
        }

        if ( !text && Presentation.Mode == PresentationMode.Highlight && _app.StepHighlightRadius( _highlightScroll.Take( input ) ) is { } highlight )
        {
            return highlight;
        }

        var current = text
            ? State.Session.Tools.Text.Size
            : State.Session.Tools.StyleFor( EraserBrush.WidthOwner( tool ) ).Width;

        return _app.SetDefaultProperty( text ? DomainTokens.DrawingPropertyNames.FontSize : DomainTokens.DrawingPropertyNames.Width,
            new PropertyValue.Number( current + input.Steps * step ) );
    }

    /// <summary>Ends the edit under way as a cancelled capture does, for an edit whose press the canvas does not hold captured.</summary>
    internal void CancelEdit( ) => Cancel( );

    private Outcome Cancel( )
    {
        CancelPolygonDraft( );
        _selection.CancelPress( );
        Presentation.EndInk( );
        Gesture?.Cancel( );
        _pointer = _pointer.After( CanvasGestureEvent.Canceled );
        State.SettleView( );

        return Outcome.Consumed;
    }

    internal Outcome FinishBend( )
    {
        if ( Gesture is not ResizeSession { IsBend: true } bend )
        {
            return Outcome.Ignored;
        }

        _pointer = _pointer.After( CanvasGestureEvent.BendFinished );
        var result = bend.Commit( );
        State.ReleasePreview( bend );
        var outcome = result is null ? Outcome.Consumed : _app.Apply( result, bend.Label );

        return outcome.Combine( _app.CancelCapture( "Bend finished before style change" ) );
    }

    internal void StopViewPan( ) => _pointer = _pointer.After( CanvasGestureEvent.ViewStopped );

    /// <summary>
    /// Nothing points at the overlay any more, as once a finger lifts with no pointer over it: the eraser's outline and the laser's or
    /// spotlight's place go. Only a real loss, not the pointer moving onto the chrome, where the effects stay where they were. True when
    /// something shown went, which needs a frame even if nothing else took the leave.
    /// </summary>
    internal bool PointerGone( )
    {
        var shown = _brush is not null || Presentation.Shown;
        _brush = null;
        Presentation.Leave( );

        return shown;
    }

    private Outcome LostFocus( )
    {
        _brush = null;
        ForgetSpaceClaim( );
        Presentation.Leave( );

        return Cancel( );
    }

    public void Build( DisplayListBuilder builder, LayoutContext layout ) => Build( builder, layout, recording: false );

    internal void Build( DisplayListBuilder builder, LayoutContext layout, bool recording )
    {
        // A replay shows its frame in the scene's place; the session keeps the scene as it is.
        var scene = State.ShownScene;
        builder.Add( BackgroundNode( layout.Viewport, State.ShownBackdrop ) );

        var documentNodes = _documentNodes.For( scene.Shapes, State.Kinds, State.ShapeContext );
        var preview = State.Overlay?.CaptureVisual( );
        var redaction = (Gesture as DrawShapeSession)?.Redaction;
        if ( !documentNodes.IsEmpty || redaction is not null )
        {
            builder.Add( DocumentNode( documentNodes, preview, redaction ) );
        }
        else
        {
            // An empty page keeps no earlier page's drawing alive.
            _documentNode = null;
        }

        if ( redaction is null && State.Overlay is { RenderAdded: true, Added: { } added } )
        {
            builder.Add( new( new( NodeLayer.Live, LocalNames.Draft, 0, added.Id ), State.Kinds.WorldBounds( added, State.ShapeContext ), NodeSpace.World,
                added ) );
        }

        if ( recording )
        {
            // Live pen ink is drawn by the gesture. Other gestures draw editing aids over the document preview.
            (Gesture as DrawStrokeSession)?.Build( builder, layout );
        }
        else
        {
            BuildToolAids( builder, layout );
        }

        if ( _polygonDraft is { Stale: false } draft )
        {
            draft.Build( builder );
        }

        if ( !recording )
        {
            _selection.Build( builder, preview );
        }

        var penColor = State.Session.Tools.StyleFor( Tool.Pen ).Stroke;
        Presentation.Build( builder, layout.Viewport, State.HidePresentation, State.PassingThrough, State.Clock.Timestamp,
            State.PresentationConfig, State.SpotlightMagnification, penColor );
        if ( !recording && !State.HidePresentation )
        {
            _recognitionChip?.Build( builder );
        }
    }

    private void BuildToolAids( DisplayListBuilder builder, LayoutContext layout )
    {
        Gesture?.Build( builder, layout );
        if ( BrushVisual( ) is { } brush )
        {
            builder.Add( new( new( NodeLayer.Presentation, LocalNames.EraserBrush, 0 ), Rect2
                .FromPoints( brush.Center, brush.Center )
                .Inflate( brush.Radius + 2 ), NodeSpace.Screen, brush ) );
        }

        BuildToolPreview( builder, layout );
    }

    /// <summary>The board or desktop behind the drawing over the whole output, kept while the output and what it shows stay.</summary>
    private DisplayNode BackgroundNode( Size2 viewport, Backdrop backdrop )
    {
        var bounds = new Rect2( 0, 0, viewport.Width, viewport.Height );
        if ( _backgroundNode is not { } kept || kept.Bounds != bounds || !Equals( kept.Payload, backdrop ) )
        {
            _backgroundNode = new( new( NodeLayer.Background, NodeOwners.Scene, 0 ), bounds, NodeSpace.Screen, backdrop );
        }

        return _backgroundNode;
    }

    /// <summary>The document's node, kept from frame to frame while its nodes, preview and draft are the ones it shows.</summary>
    private DisplayNode DocumentNode( ImmutableArray<DisplayNode> nodes, ShapePreviewVisual? preview, RedactionShape? draft )
    {
        if ( _documentNode?.Payload is DocumentVisual kept && kept.Nodes == nodes && ReferenceEquals( kept.Preview, preview ) &&
             ReferenceEquals( kept.Draft, draft ) )
        {
            return _documentNode;
        }

        _documentNode = new( new( NodeLayer.Document, NodeOwners.Document, 0 ), default, NodeSpace.World,
            new DocumentVisual( nodes, preview ) { Draft = draft } );

        return _documentNode;
    }

    /// <summary>The pixel brush outline, a ring or an upright square, follows the pointer over the canvas, in screen units at the current zoom.</summary>
    private EraserBrushVisual? BrushVisual( )
    {
        if ( _brush is not { } center || !ShowsPixelBrush( ) )
        {
            return null;
        }

        return new( center, EraserBrush.Radius( State.Session.Tools ) * State.Viewport.Zoom, State.EraserShape );
    }

    private bool ShowsPixelBrush( )
    {
        var tool = Gesture is null ? State.Session.Tools.CurrentTool : PressTool ?? State.Session.Tools.CurrentTool;

        return tool == Tool.Eraser && State.EraserMode == EraserMode.Pixel && Presentation.Mode == PresentationMode.None &&
               !State.HidePresentation && !State.Modal && _pointer is not (CanvasGesture.Pan or CanvasGesture.BoardMove);
    }
}

file static class LocalNames
{
    internal const string Draft = "draft";

    internal const string EraserBrush = "eraser-brush";
}
