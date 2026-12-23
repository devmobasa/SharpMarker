using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Capture;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Notices;
using SharpMarker.Interaction.Presentation;
using SharpMarker.Interaction.Recording;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Sessions;

namespace SharpMarker.Interaction.Runtime.Host;

public enum QuestionTarget
{
    Screen, Region, Window
}

public abstract record QuestionResult
{
    public sealed record Send( Session Snapshot, Viewport View, Rect2? Region ) : QuestionResult
    {
        public ImmutableArray<ShapeId> DrawingOrder { get; init; } = [];
    }

    public sealed record Cancel : QuestionResult;

    public sealed record Unavailable : QuestionResult;
}

/// <summary>Owner-thread drawing and input for one question. The host delivers the immutable answer and closes the surface.</summary>
public sealed partial class ScreenQuestion
{
    internal static readonly SurfaceId Surface = new( QuestionNames.Surface );

    private readonly InteractionRuntime _owner;

    private QuestionStage _stage;

    private readonly Viewport _beforeView;

    private readonly Func<Outcome> _restoreMode;

    private readonly Func<Outcome> _restoreEditing;

    private readonly BoardId? _beforeBoard;

    private EraserShape _beforeEraserShape;

    private float _beforeSpotlightMagnification;

    private readonly Dictionary<ShapeId, int> _drawingOrder = [];

    private ScreenQuestion( InteractionRuntime owner, string question, QuestionTarget target )
    {
        _owner = owner;
        Question = question;
        Target = target;
        BeforeSession = owner.PersistenceSnapshot;
        _beforeView = owner.State.Viewport;
        _beforeEraserShape = owner.State.EraserShape;
        _beforeSpotlightMagnification = owner.State.SpotlightMagnification;
        _restoreEditing = SaveEditingState( );
        _restoreMode = owner.State.ChromeMode switch
        {
            ChromeMode.Focus => owner.Chrome.ToggleFocus,
            ChromeMode.Presenter => owner.Presenter.SaveForQuestion( ),
            ChromeMode.Passthrough => owner.Passthrough.SaveForQuestion( ),
            _ => static ( ) => Outcome.Consumed
        };
        _beforeBoard = owner.State.PreviousBoard;
        _stage = QuestionStage.Begin( target );
    }

    internal string Question { get; }

    internal QuestionTarget Target { get; }

    internal Session BeforeSession { get; private set; }

    public Outcome Opening { get; private set; } = Outcome.Ignored;

    public QuestionResult? Result => (_stage as QuestionStage.Finished)?.Result;

    private Func<Outcome> SaveEditingState( )
    {
        var state = _owner.State;
        var selection = (state.Selection, state.Primary);
        var tools = (state.StickyNoteMode, state.NextNoteColor, state.EraserMode);
        var repeat = _owner.Repeat;
        var presentation = _owner.Canvas.Presentation;
        var pointer = (presentation.Mode, presentation.Clicks, _owner.InputHud.On);
        var preferences = PointerPreferences( );

        return ( ) =>
        {
            state.StickyNoteMode = tools.StickyNoteMode;
            state.NextNoteColor = tools.NextNoteColor;
            state.EraserMode = tools.EraserMode;
            state.EraserShape = _beforeEraserShape;
            state.SpotlightMagnification = _beforeSpotlightMagnification;
            _owner.Repeat = repeat;

            if ( presentation.Mode != pointer.Mode )
            {
                presentation.Toggle( pointer.Mode );
            }

            presentation.SetClicks( pointer.Clicks );
            _owner.InputHud.On = pointer.On;
            _owner.Publisher.Select( selection.Selection, selection.Primary );

            return ApplyChangedPointers( preferences );
        };
    }

    private (bool Clicks, bool InputHud) PointerPreferences( ) =>
        (_owner.Remembered( OverlayPreference.ClickHighlights ), _owner.Remembered( OverlayPreference.InputHud ));

    /// <summary>
    /// Click highlights and the input HUD follow a setting that changed during the question. They go through Presenter mode, as in an ordinary
    /// reload, so that leaving it later does not turn off what the setting now turns on.
    /// </summary>
    private Outcome ApplyChangedPointers( (bool Clicks, bool InputHud) before )
    {
        var now = PointerPreferences( );
        if ( now == before )
        {
            return Outcome.Ignored;
        }

        if ( now.Clicks != before.Clicks )
        {
            _owner.Presenter.ConfigureClicks( now.Clicks );
        }

        if ( now.InputHud != before.InputHud )
        {
            _owner.Presenter.ConfigureInputHud( now.InputHud );
        }

        return _owner.Presenter.Reconcile( );
    }

    /// <summary>What comes back after the question takes the settings a reload changed; the user's own choices stay.</summary>
    internal void ReloadSettings( AppConfig previous, AppConfig config )
    {
        var tools = SessionDefaults.ReloadDrawingTools( BeforeSession.Tools, previous.Drawing, config.Drawing );
        if ( tools != BeforeSession.Tools )
        {
            BeforeSession = BeforeSession with { Tools = tools };
        }

        if ( config.Drawing.EraserShape != previous.Drawing.EraserShape )
        {
            _beforeEraserShape = _owner.State.EraserShape;
        }

        if ( config.Overlay.SpotlightMagnification != previous.Overlay.SpotlightMagnification )
        {
            _beforeSpotlightMagnification = _owner.State.SpotlightMagnification;
        }
    }

    private void Reflow( )
    {
        var view = _owner.State.Viewport;
        if ( view.Size != _beforeView.Size || view.SurfaceOffset != _beforeView.SurfaceOffset )
        {
            CaptureFailed( );
        }
    }

    private void Closed( )
    {
        HoverBadge( null );
        Cancel( );
        _owner.State.Surfaces.Remove( NoteEditor );
        _owner.Decisions.Remove( DecisionKind.ScreenQuestion );
    }

    internal Outcome Cancel( )
    {
        Change( new QuestionEvent.Ended( new QuestionResult.Cancel( ) ) );

        return Outcome.Consumed;
    }

    internal void CaptureFailed( ) => Change( new QuestionEvent.Ended( new QuestionResult.Unavailable( ) ) );

    internal void Pick( Rect2 region ) => Change( new QuestionEvent.Picked( region ) );

    internal void LeftPicker( )
    {
        if ( _stage is QuestionStage.Selecting )
        {
            Cancel( );
        }
    }

    internal void RememberMarks( Scene scene )
    {
        if ( _stage is QuestionStage.Finished )
        {
            return;
        }

        foreach ( var shape in scene.Shapes )
        {
            _drawingOrder.TryAdd( shape.Id, _drawingOrder.Count );
        }
    }

    internal Outcome Send( )
    {
        if ( _stage is QuestionStage.Marking marking && _owner.State.Viewport.Frozen is { Verified: true } &&
             !EditorOwnsKey( KeyCode.Enter ) && !_owner.Router.ButtonsHeld && _owner.Decisions.ShowsQuestionDisclosure )
        {
            var view = _owner.State.Viewport.Reset( ) with { Frozen = _owner.State.Viewport.Frozen };
            var result = new QuestionResult.Send( _owner.State.Session, view, marking.Region ) { DrawingOrder = DrawingOrder( ) };

            Change( new QuestionEvent.Ended( result ) );
        }

        return Outcome.Consumed;
    }

    private ImmutableArray<ShapeId> DrawingOrder( )
    {
        var firstSeen = _drawingOrder.OrderBy( static item => item.Value ).Select( static item => item.Key );
        var chosen = _owner.State.Scene.QuestionMarkOrder;
        if ( chosen.IsEmpty )
        {
            return [.. firstSeen];
        }

        return [.. chosen.Union( firstSeen )];
    }

    internal static Func<UiText, string>? AdmissionRefusal( InteractionRuntime owner )
    {
        if ( !CanCapture( owner ) )
        {
            return static text => text.Capture.QuestionCaptureUnavailable;
        }

        if ( HasWorkInProgress( owner ) )
        {
            return static text => text.AppNotices.OperationBusy;
        }

        return owner.Decisions.CanShowQuestion ? null : static text => text.Capture.QuestionNeedsSpace;
    }

    private static bool CanCapture( InteractionRuntime owner ) => owner.RegionPicking.DirectCapture && owner.State.Config.Capture.Enabled;

    internal static ScreenQuestion? Open( InteractionRuntime owner, string text, QuestionTarget target, ExternalCommandOrigin origin )
    {
        var refusal = AdmissionRefusal( owner );
        if ( refusal is not null )
        {
            if ( CanCapture( owner ) )
            {
                owner.State.Notices.Tell( refusal( owner.UiText ) );
                owner.SettleWithoutOutcome( );
            }

            return null;
        }

        var practice = owner.Onboarding.EndPractice( );
        var question = new ScreenQuestion( owner, text, target );
        var settle = owner.Scenes.FinishForSceneChange( keepExistingText: true );
        var leaveMode = owner.Chrome.LeaveChromeMode( null );
        owner.Canvas.Presentation.ClearMode( );
        var before = question.BeforeSession;
        var scratch = Session.Create( before.Info.Name, start: BoardId.Overlay ) with { Tools = before.Tools, CanvasAnchor = before.CanvasAnchor };
        owner.Publisher.SetQuestion( question );
        owner.State.Surfaces.Push( new QuestionInput( question ) );
        owner.Publisher.Publish( scratch );
        owner.ChangeView( question._beforeView.Reset( ) with { Offset = default, Frozen = question._beforeView.Frozen } );
        owner.Decisions.ShowQuestion( question );
        owner.State.Notices.Tell( owner.UiText.Feedback.OutsideCommand( owner.UiText.Capture.QuestionCaption, origin == ExternalCommandOrigin.Agent ) );

        var started = question.StartCapture( );
        question.Opening = owner.SettleAfterChange( practice.Combine( settle ).Combine( leaveMode ).Combine( started ) );

        return question;
    }

    private static bool HasWorkInProgress( InteractionRuntime owner ) =>
        owner.Canvas.HasGesture || owner.Router.ButtonsHeld || owner.Router.Captured is not null || owner.Typing ||
        owner.Styles.Active is not null || owner.ImageCrop is not null || owner.Playback.Running ||
        owner.TouchInput.Recognizing || owner.Scenes.TouchView.Active || owner.RegionPicking.Picking ||
        owner.State.Drawing.Requested is DrawRequest.OneStroke or DrawRequest.Held ||
        owner.State.Recording != RecordingPhase.Idle || owner.State.Operations.HasPending ||
        owner.State.Viewport.Frozen is { Verified: false } || owner.Publisher.Question is not null || HasOpenEditorOrPanel( owner );

    private static bool HasOpenEditorOrPanel( InteractionRuntime owner ) =>
        owner.State.Surfaces.Any( static surface => !InteractionRuntime.Permanent( surface ) && InteractionRuntime.HoldsTheToolbar( surface ) );

    private Outcome StartCapture( )
    {
        if ( Target != QuestionTarget.Screen )
        {
            return _owner.RegionPicking.Begin( new QuestionPurpose( this ) );
        }

        return _owner.State.Viewport.Frozen is null ? _owner.Scenes.RequestZoomCapture( verified: true ) : Outcome.Consumed;
    }

    internal Outcome Close( )
    {
        if ( !ReferenceEquals( _owner.Publisher.Question, this ) )
        {
            return Outcome.Ignored;
        }

        Cancel( );
        var state = _owner.State;
        var view = RestoredView( state.Viewport );
        var settle = _owner.Scenes.FinishForSceneChange( );
        var leaveMode = _owner.Chrome.LeaveChromeMode( null );
        _owner.Publisher.Publish( BeforeSession );
        _owner.Publisher.SetQuestion( null );
        state.PreviousBoard = _beforeBoard;

        var cleanup = Outcome.Consumed;
        if ( view.Frozen is null )
        {
            cleanup = new( true, [new ClearFrozenAsset( ), .. state.Freeze.CancelCapture( ).Select( id => ( Effect ) new CancelOperation( id ) )] );
        }

        _owner.ChangeView( view );

        var mode = _restoreMode( );
        var editing = _restoreEditing( );

        return _owner.SettleAfterChange( settle.Combine( leaveMode ).Combine( cleanup ).Combine( mode ).Combine( editing ) );
    }

    private Viewport RestoredView( Viewport current )
    {
        if ( _beforeView.Size != current.Size || _beforeView.SurfaceOffset != current.SurfaceOffset )
        {
            return _beforeView.Reset( ) with { Size = current.Size, SurfaceOffset = current.SurfaceOffset };
        }

        return _beforeView.Frozen is { } before && current.Frozen?.Asset != before.Asset ? _beforeView.Reset( ) : _beforeView;
    }

    private void Change( QuestionEvent change ) => _stage = QuestionStage.After( _stage, change );

    private bool EditorOwnsKey( KeyCode key ) => _owner.Router.AcceptsText || key == KeyCode.Enter && _owner.Canvas.HasFreeformDraft;

    private sealed class QuestionInput( ScreenQuestion question ) : ISurface
    {
        private const float BadgeDragThresholdPixels = 4;

        private readonly record struct BadgePress( ShapeId Mark, PointerButton Button );

        private BadgePress? _badgePress;

        public SurfaceId Id => Surface;

        public SurfaceTraits Traits => SurfaceTraits.AcceptsKeys;

        public int StackOrder => 1;

        public bool WantsKeys => false;

        public bool Contains( Point2 point ) => question.BadgeAt( point ) is not null;

        public string Cursor( Point2 point ) => Contains( point ) ? "pointer" : "default";

        public Claim ClaimPointer( Point2 point, MouseButton? button ) =>
            (button is MouseButton.Left or MouseButton.Right && Contains( point )) ? Claim.Capture : Claim.None;

        private BadgePress? BeginBadgePress( PointerButton button ) =>
            question.BadgeAt( button.Position ) is { } mark ? new( mark, button ) : null;

        private static bool HasDragged( BadgePress press, Point2 point ) =>
            (point - press.Button.Position).Length >= BadgeDragThresholdPixels;

        private Outcome HandleBadgePointer( InputEvent? input )
        {
            var press = _badgePress;
            _badgePress = input switch
            {
                PointerButton { Pressed: true, Button: MouseButton.Left or MouseButton.Right } button when press is null => BeginBadgePress( button ),
                PointerButton button when button.Button == press?.Button.Button => null,
                PointerMoved motion when press is { } started && HasDragged( started, motion.Position ) => null,
                null or PointerLeft or InteractionCanceled => null,
                _ => press
            };

            if ( input is PointerButton { Pressed: false } release && press is { } click && IsBadgeClick( click, release ) )
            {
                return FinishBadgeClick( click, release );
            }

            return input is PointerButton ? Outcome.Consumed : Outcome.Ignored;
        }

        private bool IsBadgeClick( BadgePress press, PointerButton release ) =>
            press.Button.Button == release.Button && !HasDragged( press, release.Position ) && question.BadgeAt( release.Position ) == press.Mark;

        private Outcome FinishBadgeClick( BadgePress press, PointerButton release )
        {
            if ( release.Button == MouseButton.Right || (press.Button.Mods | release.Mods) == Modifiers.None )
            {
                question.HoverBadge( null );

                return question.OpenBadgeMenu( press.Mark, release.Position );
            }

            return question.SelectBadge( press.Mark );
        }

        public long? NextDeadline( long now ) => null;

        public void Build( DisplayListBuilder builder, LayoutContext layout ) => question.BuildMarkNumbers( builder );

        public void Reflow( ) => question.Reflow( );

        public void Closed( )
        {
            HandleBadgePointer( null );
            question.Closed( );
        }

        public bool GuardsInput( InputEvent input ) => input is ViewGestureEvent ||
            input is Scrolled { Axis: ScrollAxis.Vertical } scroll && CanvasSurface.IsZoomWheel( scroll.Mods ) && !question._owner.Canvas.HoldsShapeDrag;

        public Outcome? Guard( InputEvent input )
        {
            if ( !GuardsInput( input ) )
            {
                return null;
            }

            return input is ViewGestureUpdated or ViewGestureEnded ? Outcome.Consumed : RefuseChange( question._owner );
        }

        public bool WantsKey( KeyEvent key ) =>
            key.Mods == Modifiers.None && key.Key is KeyCode.Enter or KeyCode.Escape && !question.EditorOwnsKey( key.Key );

        public Outcome Handle( InputEvent input )
        {
            if ( input is PointerButton or PointerMoved or PointerLeft or InteractionCanceled )
            {
                var handled = HandleBadgePointer( input );

                return handled.Combine( UpdateHover( input ) );
            }

            if ( input is not KeyEvent key || !WantsKey( key ) )
            {
                return Outcome.Ignored;
            }

            if ( !key.Pressed || key.Repeat )
            {
                return Outcome.Consumed;
            }

            return key.Key == KeyCode.Enter ? question.Send( ) : question.Cancel( );
        }

        private Outcome UpdateHover( InputEvent input ) => input switch
        {
            PointerMoved { Held: PointerButtons.None } motion => question.HoverBadge( motion.Position ),
            PointerMoved when _badgePress is null => question.HoverBadge( null ),
            PointerLeft or InteractionCanceled => question.HoverBadge( null ),
            _ => Outcome.Ignored
        };
    }
}

internal static class QuestionNames
{
    internal const string Surface = "screen_question";

    internal const string NumberMenu = "question_mark_number";

    internal const string NoteEditor = "question_mark_note";

    internal const string Space = " ";
}
