using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Interaction.Boards;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Chrome;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Notices;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Presentation;
using SharpMarker.Interaction.Recording;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Runtime.Host;

internal sealed class CanvasContext : DocumentReadContext, ICanvasContext
{
    public UiText UiText => _owner.UiText;

    public Outcome? HandleForwardedShortcut( KeyEvent key ) => _owner.HandleForwardedShortcut( key );

    public bool CanStartTourTap( KeyEvent key ) => _owner.Onboarding.CanNavigate( key );

    public bool IsTourOnBackgroundStep => _owner.Onboarding.BackgroundStep;

    public Outcome ContinueTourFromSpace( KeyEvent key ) =>
        _owner.Onboarding.CanNavigate( key, pressed: false ) ? _owner.Onboarding.Continue( ) : Outcome.Ignored;

    public int RecognitionSensitivity => _owner.State.Config.Drawing.RecognitionSensitivity;

    /// <summary>Whether the Shape Pen names the shape it recognized.</summary>
    public bool ShapeRecognitionFeedback => _owner.State.Config.Drawing.ShapeRecognitionFeedback;

    /// <summary>How near a click must land to a shape to pick it, in screen pixels.</summary>
    public float HitTolerance => _owner.State.Config.Drawing.HitTolerance;

    public TabletConfig Tablet => _owner.State.Config.Tablet;

    public DrawingConfig Drawing => _owner.State.Config.Drawing;

    public bool CanOfferDragToolHint( Modifiers mods ) => _owner.CanOfferDragToolHint( mods );

    /// <summary>The paper the Shape Pen puts shapes on: the shown board's, plain where none is drawn, unless snapping is turned off.</summary>
    public Paper ShapePaper => _owner.State.Config.Drawing.ShapeRecognitionPaperSnap ? _owner.State.Backdrop.Paper : Paper.Plain;

    /// <summary>Whether a shape dragged shows its size by the pointer.</summary>
    public bool ShowShapeSize => _owner.State.Config.Drawing.ShowShapeSize;

    public bool SmartGuides => _owner.State.Config.Drawing.SmartGuides;

    public bool ArrowsAttach => _owner.State.Config.Drawing.ArrowsAttach;

    /// <summary>The toolbar setting that shows the current tool, its colour and its width in a bubble beside the pointer.</summary>
    public bool ShowToolPreview => _owner.State.Toolbar.ShowToolPreview;

    /// <summary>Whether the current chrome mode hides the tool preview.</summary>
    public bool ChromeHidesToolPreview => _owner.State.ChromeHidesToolPreview;

    public Rgba NextNoteColor => _owner.State.NextNoteColor;

    /// <summary>A right-click on the canvas opens the canvas menu or Properties; off, as Wayscriber's context_menu.enabled, it does nothing.</summary>
    public bool ContextMenu => _owner.State.Config.Overlay.ContextMenu;

    public string UndoHint => _owner.Commands.ShownKeys( _owner.Commands.Get( CommandNames.Undo ).Id );

    public void ReportEditFailure( Exception error ) => _owner.ReportEditFailure( error );

    /// <summary>How many things the user has done; two clicks one action apart had nothing between them.</summary>
    public long Actions => _owner.Actions;

    ScenePreview? ICanvasPresentation.Overlay => Overlay;

    private readonly InteractionRuntime _owner;

    internal CanvasContext( InteractionRuntime owner ) : base( owner.State ) => _owner = owner;

    /// <summary>The scene as the canvas shows it, a replay's frame while one plays.</summary>
    public Scene ShownScene => _owner.State.ShownScene;

    /// <summary>A drawing tool pressed on the canvas or finished a stroke now.</summary>
    public void Drew( long timestamp ) => _owner.State.DrawnAt = timestamp;

    public bool TabHeld => _owner.Held.Tab;

    public EraserMode EraserMode => _owner.State.EraserMode;

    public EraserShape EraserShape => _owner.State.EraserShape;

    public bool Typing => _owner.Typing;

    public bool Cropping => _owner.ImageCrop is not null;

    public bool CaptureEnabled => _owner.State.Config.Capture.Enabled;

    public PresentationConfig PresentationConfig => _owner.State.Config.Overlay;

    public float SpotlightMagnification => _owner.State.SpotlightMagnification;

    public Outcome AdjustSpotlight( float steps ) => _owner.Chrome.AdjustSpotlight( steps );

    public Outcome? StepHighlightRadius( int steps ) => _owner.StyleView.StepHighlightRadius( steps );

    public SurfaceId? PointerOwner => _owner.Router.PointerOwner;

    public SurfaceId? Captured => _owner.Router.Captured;

    public bool Modal => _owner.State.Surfaces.Any( static surface => surface.Traits.HasFlag( SurfaceTraits.Modal ) );

    public bool HidePresentation => _owner.State.Surfaces.Any( static surface => surface.Traits.HasFlag( SurfaceTraits.HidePresentation ) );

    /// <summary>Whether a surface open has one of <paramref name="traits"/>; it allocates nothing, for checks made on every frame.</summary>
    public bool HasSurfaceWith( SurfaceTraits traits )
    {
        var items = _owner.State.Surfaces.Items;
        for ( var index = 0; index < items.Count; index++ )
        {
            if ( (items[index].Traits & traits) != 0 )
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Passthrough with drawing asked for: Escape stops the drawing before anything else it would do.</summary>
    public bool DrawingInPassthrough => _owner.State.ChromeMode == ChromeMode.Passthrough && _owner.State.Drawing.Requested != DrawRequest.Off;

    /// <summary>Presenter mode keeps the locked Laser: presses on the canvas show click highlights and draw nothing.</summary>
    public bool ToolLocked => _owner.State.PresenterToolLocked;

    /// <summary>Passthrough with input reaching the desktop: the laser and spotlight, which follow a pointer the overlay no longer sees, hide.</summary>
    public bool PassingThrough => _owner.Passthrough.PassingThrough;

    public bool IsRecording => _owner.State.Recording == RecordingPhase.Recording;

    public bool FollowsEscape( KeyEvent input )
    {
        var guard = TimeSpan.FromMilliseconds( LocalNames.EscapeGuardMilliseconds );

        return _owner.Held.PreviousPress is { Key: KeyCode.Escape } previous && input.Timestamp < Clock.After( previous.Timestamp, guard );
    }

    public bool StickyNoteArmed => _owner.State.StickyNoteArmed;

    public bool StatusVisible => _owner.State.StatusBarShown;

    public bool FreezeHeldByUser => _owner.State.Freeze.HeldByUser;

    public string? Notice => _owner.State.Notices.Text;

    public NoticeKind NoticeKind => _owner.State.Notices.Kind;

    public bool IsBusy( OperationSlot slot ) => _owner.State.Operations.IsBusy( slot );

    public bool IsHeld( OperationHold hold ) => _owner.State.Operations.IsHeld( hold );

    /// <summary>The session, tools, selection, chrome, view, notice and activity revisions the status was formatted at.</summary>
    private (long, long, long, long, long, long, long) _statusRevisions;

    /// <summary>What else it was formatted for, which the revisions do not count.</summary>
    private (ToolSettings? Previewed, PresentationMode Mode, bool Clicks, bool Toolbar, ToolbarDisplay Display, FontCatalog? Fonts, bool PaletteHint)?
        _statusInputs;

    private StatusVisual? _status;

    private CommandCatalog? _statusCatalog;

    private string _help = "";

    private string _helpBindings = "";

    private string _restoreToolbar = "";

    private string _palette = "";

    /// <summary>How many monitors the overlay covers at once.</summary>
    public int ViewCount => _owner.State.ViewCount;

    /// <summary>
    /// The status line, formatted again when a revision it reads counts a change, or when the tools a picker previews, the presentation, the
    /// toolbar's visibility, the fonts or the palette hint change. The tools a picker previews change at every pointer move and count in no
    /// revision; only whether the toolbar shows matters, so dragging it, which the toolbar revision counts, does not format the status again.
    /// </summary>
    public StatusVisual Status( PresentationMode mode, bool clicks )
    {
        var state = _owner.State;
        var revisions = state.Revisions;
        var counted = (revisions.Session, revisions.Tools, revisions.Selection, revisions.Chrome, revisions.View, state.Notices.Revision,
            state.Operations.History.Version);
        var paletteHint = _owner.Onboarding.PaletteHintShown;
        var inputs = (state.PreviewTools, mode, clicks, state.Toolbar.Visible, state.Toolbar.Display, _owner.Styles.Fonts, paletteHint);
        if ( _status is not null && _statusRevisions == counted && _statusInputs == inputs )
        {
            return _status;
        }

        if ( !ReferenceEquals( _statusCatalog, _owner.Commands ) )
        {
            _statusCatalog = _owner.Commands;

            // The pill names one key, F1 when it is bound, as wayscriber's does; its tooltip lists them all.
            var help = _owner
                .Commands.Bindings( _owner.Commands.Get( CommandNames.ToggleHelp )
                    .Id )
                .Select( binding => binding.Display )
                .ToArray( );

            _help = help.FirstOrDefault( key => key == LocalNames.F1 ) ?? help.FirstOrDefault( ) ?? "";
            _helpBindings = string.Join( " / ", help );
            _palette = _owner
                           .Commands.Bindings( _owner.Commands.Get( CommandNames.OpenCommandPalette )
                               .Id )
                           .FirstOrDefault( )
                           .Display ??
                       "";

            _restoreToolbar = _owner
                                  .Commands.Bindings( _owner.Commands.Get( CommandNames.FocusToolbar )
                                      .Id )
                                  .FirstOrDefault( )
                                  .Display ??
                              "";
        }

        _statusRevisions = counted;
        _statusInputs = inputs;

        return _status = StatusFormat.For( state, mode, clicks, _help, _owner.UiText, _restoreToolbar, _helpBindings, paletteHint ? _palette : "" );
    }

    public Outcome Execute( string name, Modifiers mods = Modifiers.None ) => _owner.Execute( name, mods: mods );

    public Outcome CommitRedaction( RedactionShape shape ) => _owner.Redactions.Commit( shape );

    public Outcome Apply(
        EditResult<Scene> result, string label, bool warnSkippedLocks = false, PublicationIntent intent = PublicationIntent.Edit ) =>
        _owner.Publisher.Apply( result, label, warnSkippedLocks: warnSkippedLocks, intent: intent );

    public Outcome Apply(
        EditResult<Scene> result, string label, out bool published, bool warnSkippedLocks = false, PublicationIntent intent = PublicationIntent.Edit ) =>
        _owner.Publisher.Apply( result, label, out published, warnSkippedLocks: warnSkippedLocks, intent: intent );

    public bool AdmitNewShapes( int count ) => _owner.Publisher.AdmitNewShapes( count );

    public bool CanAdmitNewShapes( int count ) => _owner.Publisher.CanAdmitNewShapes( count );

    public void Select( IEnumerable<ShapeId> ids, ShapeId? primary = null ) => _owner.Publisher.Select( ids, primary );

    public Outcome BeginText( Point2 point ) => _owner.Text.BeginText( point );

    public Outcome FinishPlacedText( ) => _owner.Text.Active is { IsExisting: true } ? _owner.Text.FinishText( keep: true, exit: false ) : Outcome.Ignored;

    public Outcome OpenContextAt( Point2 position, bool onObject ) => _owner.Chrome.OpenContextAt( position, onObject );

    public Outcome OpenProperties( ) => _owner.Chrome.OpenProperties( );

    public Outcome SetDefaultProperty( string id, PropertyValue value ) => _owner.Styles.SetDefaultProperty( id, value );

    public Outcome ResetZoom( ) => _owner.Scenes.ResetZoom( );

    public Outcome HandleViewGesture( ViewGestureEvent input ) => _owner.Scenes.TouchView.Handle( input );

    public Outcome HandleTouchTap( TouchTap input )
    {
        if ( !_owner.TouchInput.AcceptsTap( input.Fingers ) )
        {
            return Outcome.Consumed;
        }

        _owner.Onboarding.Learn( DiscoveryTip.TouchGestures );
        var command = input.Fingers == 2 ? CommandNames.Undo : CommandNames.Redo;
        var before = _owner.State.Session.Histories[_owner.State.Scene.Id];
        var outcome = _owner.Execute( command, anchor: input.Position );
        var after = _owner.State.Session.Histories[_owner.State.Scene.Id];
        var succeeded = input.Fingers == 2 ? after.Undo.Length < before.Undo.Length : after.Redo.Length < before.Redo.Length;
        if ( succeeded )
        {
            _owner.State.Notices.Tell( _owner.Commands.Get( command ).Label );
        }

        return outcome;
    }

    public void NoteFingerStroke( )
    {
        if ( _owner.TouchInput.DeliveringFingerPointer )
        {
            _owner.Onboarding.NoteFingerStroke( );
        }
    }

    public void NoteZoomUse( ) => _owner.Onboarding.Learn( DiscoveryTip.ZoomChip );

    public Outcome RequestBackgroundForWheel( Viewport before ) => _owner.Scenes.RequestBackgroundForWheel( before );

    public Outcome CancelCapture( string reason ) => _owner.Router.CancelCapture( reason );

    public Outcome CancelExport( ) => _owner.CancelSlot( OperationSlot.Export );

    /// <summary>Stops waiting for the desktop freeze; each queued redaction is added as Secure.</summary>
    public Outcome CancelPendingRedactions( ) => _owner
        .Redactions.Fail( deliberate: true )
        .Combine( Outcome.Consumed );

    public void SetViewport( Viewport viewport ) => _owner.ChangeView( viewport );

    public bool BoardMovable => _owner.Scenes.BoardMovable;

    public Outcome MoveBoard( Vector2 delta ) => _owner.Scenes.MoveBoard( delta );

    public bool SpaceHeld => _owner.Held.Space;

    public bool HasShortcut( KeyEvent key ) => _owner.Commands.Matches( key )
                                                     .Count >
                                                 0;

    public Outcome OpenRadialMenu( Point2 at, bool flick ) => _owner.OpenRadialMenu( at, flick );

    public void BeginViewPan( ) => _owner.ViewMotion.BeginHeld( );

    /// <summary>A pan or a board's move is over: the view settles, and a moved page keeps where it now stands.</summary>
    public void SettleView( )
    {
        _owner.State.Surfaces.Find<ZoomPillSurface>( )?.SettleMotion( );
        _owner.ViewMotion.Settle( );
        _owner.Scenes.SettleBoard( );
    }

    /// <summary>A gesture's preview takes the shared slot from whoever holds it, as the text being typed may when the drag is not the left button's.</summary>
    public void TakePreview( object owner, ScenePreview preview ) => _owner.State.PreviewSlot.Take( owner, preview );

    public void ReleasePreview( object owner ) => _owner.State.PreviewSlot.Release( owner );

    public void SetTool( Tool tool ) => _owner.Publisher.Publish( Session with { Tools = Session.Tools with { CurrentTool = tool } } );

    public void Tell( string message, NoticeKind kind = NoticeKind.General ) => _owner.State.Notices.Tell( message, kind );
}

file static class LocalNames
{
    /// <summary>How long after an Escape another Escape is ignored, as Wayscriber does.</summary>
    internal const int EscapeGuardMilliseconds = 400;

    internal const string F1 = "F1";
}
