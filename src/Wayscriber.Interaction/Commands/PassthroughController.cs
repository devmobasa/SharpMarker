using Wayscriber.Config;
using Wayscriber.Domain;
using Wayscriber.Interaction.Input;
using Wayscriber.Interaction.Notices;
using Wayscriber.Interaction.Operations;
using Wayscriber.Interaction.Presentation;
using Wayscriber.Interaction.Recording;
using Wayscriber.Interaction.Runtime.Core;
using Wayscriber.Interaction.Runtime.Host;

namespace Wayscriber.Interaction.Commands;

/// <summary>
/// Passthrough lets the pointer and the keyboard reach the desktop while the drawings stay on screen. The overlay gives up the keyboard and
/// takes pointer input on its chip alone. It hides the chrome as Focus mode does, since none of it could be used, ends the laser and spotlight,
/// which follow a pointer the overlay no longer sees, and clears the selection, whose handles could not be used either. It needs a
/// layer-shell compositor and the live transparent scene, with nothing modal open and nothing under way that could cover the desktop: a board,
/// an image, a freeze or a dialog would hide the windows the input reaches. Whatever brings one anyway, such as a completion or a startup
/// mode, ends passthrough.
/// </summary>
/// <remarks>
/// Passthrough is light mode: drawing can take input back for a while without leaving it. The overlay owns input while drawing is sticky,
/// while a held request has the keyboard, while a pointer contact is under way and while a drawing surface (the radial menu or the palette)
/// is open; ownership is derived from those, never stored. Otherwise input passes through.
/// </remarks>
internal sealed partial class PassthroughController
{
    private readonly InteractionRuntime _owner;

    internal PassthroughController( InteractionRuntime owner )
    {
        _owner = owner;
        Tools = new( owner );
        Question = new( State.Clock );
    }

    /// <summary>The tool passthrough draws with, and what leaving it restores.</summary>
    internal DrawingToolResolver Tools { get; }

    /// <summary>Whether the shown overlay can pass input to the desktop, as the App reports when it shows: layer-shell only.</summary>
    internal bool Supported { get; set; }

    private AppState State => _owner.State;

    private InputRouter Router => _owner.Router;

    /// <summary>Operations that take the screen or may change what shows, as a freeze, an import or a session file does.</summary>
    private static readonly OperationSlot[] Covering =
    [
        OperationSlot.Capture, OperationSlot.Review, OperationSlot.Import, OperationSlot.ZoomFreeze,
        OperationSlot.RedactionFreeze, OperationSlot.SessionFile, OperationSlot.Configurator, OperationSlot.About, OperationSlot.TextRecognition,
        OperationSlot.TrayLink
    ];

    /// <summary>Whether input was the overlay's when ownership was last settled; its loss hands held keys back.</summary>
    private bool _ownedInput;

    /// <summary>What ending passthrough by itself tells the App, until the entry point that settled it returns it.</summary>
    private Outcome _left = Outcome.Ignored;

    /// <summary>Where the chip is and how it shows, for this output and the passthrough settings.</summary>
    internal PassthroughLayout Layout => PassthroughLayout.For( State.Viewport.Size, State.Config.Passthrough );

    internal QuestionChip Question { get; }

    private Rect2? ChipArea
    {
        get
        {
            if ( Question.View is not null )
            {
                return Question.Bounds( State.Viewport.Size );
            }

            return Question.ChipOnly ? null : Layout.Chip;
        }
    }

    internal Rect2 InputArea => ChipArea ?? default;

    /// <summary>Light mode: passthrough is on, whether input passes through now or drawing has taken it.</summary>
    internal bool LightMode => State.ChromeMode == ChromeMode.Passthrough;

    /// <summary>
    /// The overlay owns input in light mode: for sticky or one-stroke drawing, a held key that has the keyboard, a gesture on the canvas or an
    /// open drawing surface. A press on the chip is not a contact: the chip answers it within the input region it already has, and neither is
    /// a gesture on another monitor, which leaves this one passing input through.
    /// </summary>
    internal bool OwnsInput => LightMode &&
                               (State.Drawing.Requested is DrawRequest.Sticky or DrawRequest.OneStroke ||
                                State.Drawing.Requested == DrawRequest.Held && State.KeyboardFocused ||
                                _owner.Canvas.HasGesture && !_gestureElsewhere ||
                                DrawingSurfaceOpen);

    /// <summary>
    /// A gesture that began on another of the overlay's monitors while this one passed input through, where the toolbar stays: it draws there
    /// until it ends, and this monitor keeps passing input through.
    /// </summary>
    private bool _gestureElsewhere;

    /// <summary>A held request still waiting for the keyboard: the keyboard is asked for, the pointer still passes through.</summary>
    internal bool AcquiringInput => LightMode && State.Drawing.Requested == DrawRequest.Held && !OwnsInput;

    /// <summary>Light mode with input reaching the desktop: keys are dropped and only the chip takes pointer input.</summary>
    internal bool PassingThrough => LightMode && !OwnsInput;

    private bool DrawingSurfaceOpen => State.Surfaces.Any( static surface => IsDrawingSurface( surface ) );

    /// <summary>
    /// The radial menu and the palette serve drawing, so neither they nor the palette's shortcut editor refuse or end light mode.
    /// </summary>
    private static bool IsDrawingSurface( ISurface surface )
    {
        return surface.Traits.HasFlag( SurfaceTraits.ServesDrawing );
    }

    internal Outcome TogglePassthrough( Action? restoreTool = null )
    {
        // Every way in comes here. In passthrough clicks go to the desktop, and the mark that stops a recording would stop answering.
        if ( State.Recording is RecordingPhase.Starting or RecordingPhase.Recording or RecordingPhase.Finishing )
        {
            return Outcome.Consumed;
        }

        if ( LightMode )
        {
            var stopped = _owner.Chrome.LeaveChromeMode( null );
            if ( State.Config.Passthrough.Notice )
            {
                State.Notices.Tell( _owner.UiText.ChromeNotices.PassthroughOff, NoticeKind.Passthrough );
            }

            return stopped;
        }

        if ( PassthroughRefusal( ) is { } refusal )
        {
            State.Notices.Tell( refusal, NoticeKind.Passthrough );

            return Outcome.Consumed;
        }

        var result = _owner.EndInProgress( InProgress.ImageCrop | InProgress.Text | InProgress.Capture, "Passthrough", exitText: true );

        result = result.Combine( _owner.TemporaryEraser.EndChoice( restore: true ) );

        // The keys held now may never be released to the overlay, which drops keys while input passes through.
        _owner.ForgetHeldInput( );

        // Leave Presenter and practice first so passthrough saves the user's own tool.
        result = result.Combine( _owner.Chrome.PrepareForChromeMode( ) );
        if ( restoreTool is null )
        {
            Tools.Enter( );
        }
        else
        {
            restoreTool( );
        }

        _owner.Publisher.Select( [] );
        var quiet = State.Notices.Save( );
        var entered = _owner.Chrome.EnterChromeMode( ChromeMode.Passthrough, _owner.UiText.ChromeNotices.Passthrough, CommandNames.TogglePassthrough );
        result = result.Combine( entered );
        _ownedInput = false;

        // No key reaches the overlay now, so the notice names the chip instead, or the way out when the chip is hidden.
        if ( State.Config.Passthrough.Notice )
        {
            State.Notices.Tell( Layout.Chip is null
                ? _owner.UiText.ChromeNotices.PassthroughLeaveHint
                : _owner.UiText.ChromeNotices.PassthroughInputReachesTheDesktopUntilDraw, NoticeKind.Passthrough );
        }
        else
        {
            State.Notices.Restore( quiet );
        }

        return result;
    }

    internal Func<Outcome> SaveForQuestion( )
    {
        var restoreTool = Tools.SaveForQuestion( );
        var drawing = State.Drawing.Requested == DrawRequest.Sticky;

        return ( ) =>
        {
            var outcome = TogglePassthrough( restoreTool );
            if ( drawing && LightMode )
            {
                outcome = outcome.Combine( Change( DrawingEvent.Stick ) );
            }

            return outcome;
        };
    }

    /// <summary>
    /// The toolbar arrived on a monitor that keeps its own passthrough: passthrough starts there as the toggle starts it, or ends quietly, as
    /// that monitor was left. Another chrome mode, such as presenting, stays, and the monitor takes input.
    /// </summary>
    internal Outcome TakeMonitorPassthrough( bool passes )
    {
        if ( passes == LightMode )
        {
            return Outcome.Consumed;
        }

        if ( !passes )
        {
            return _owner.Chrome.LeaveChromeMode( null );
        }

        if ( State.ChromeMode != ChromeMode.None )
        {
            return Outcome.Consumed;
        }

        return TogglePassthrough( );
    }

    /// <summary>Ends an active drawing request or starts one. The portal supplies a focus deadline for its held request.</summary>
    internal Outcome ToggleDrawing( long? focusDeadline )
    {
        if ( LightMode && State.Drawing.Requested != DrawRequest.Off )
        {
            return Change( DrawingEvent.Stop );
        }

        if ( focusDeadline is { } deadline )
        {
            return HoldDrawing( deadline ).Result;
        }

        var result = LightMode ? Outcome.Consumed : TogglePassthrough( );
        if ( !LightMode )
        {
            return result;
        }

        StickDrawing( );

        return result;
    }

    /// <summary>
    /// A held key was pressed: drawing until its release. Returns the request's generation for that release, or null when passthrough was
    /// refused.
    /// </summary>
    internal (Outcome Result, long? Generation) HoldDrawing( long? focusDeadline = null )
    {
        if ( ScreenQuestion.RefuseCommand( _owner, CommandNames.PassthroughDrawToggle ) is { } refusal )
        {
            return (refusal, null);
        }

        var result = LightMode ? Outcome.Consumed : TogglePassthrough( );
        if ( !LightMode )
        {
            return (result, null);
        }

        var hold = focusDeadline is null ? DrawingEvent.Hold : new DrawingEvent.HeldRequested( focusDeadline );
        Change( hold );

        return (result, State.Drawing.Generation);
    }

    /// <summary>Draws one action, then passes input through again; it enters passthrough first when needed.</summary>
    internal Outcome ArmStroke( )
    {
        var result = LightMode ? Outcome.Consumed : TogglePassthrough( );
        if ( !LightMode )
        {
            return result;
        }

        Change( new DrawingEvent.StrokeArmed( HistorySteps( ) ) );
        State.Notices.Tell( _owner.UiText.ChromeNotices.DrawingOneStrokeEscapeToStop );

        return result;
    }

    /// <summary>A held key was released, or its source can no longer deliver the release: only that held request ends.</summary>
    internal Outcome ReleaseDrawing( long generation ) => Change( new DrawingEvent.Released( generation ) );

    /// <summary>A tap keeps drawing only if the press still owns the held request.</summary>
    internal Outcome KeepDrawing( long generation )
    {
        if ( _arm is not DrawingArm.Held held || held.Generation != generation )
        {
            return Outcome.Consumed;
        }

        StickDrawing( );

        return Outcome.Consumed;
    }

    private void StickDrawing( )
    {
        Change( DrawingEvent.Stick );
        State.Notices.Tell( _owner.UiText.ChromeNotices.DrawingPassThroughOrEscapeToStop );
    }

    /// <summary>
    /// Drawing stops: text being typed is kept and its composition dropped, and input passes through once no contact or drawing surface still
    /// holds it.
    /// </summary>
    private Outcome StopDrawing( )
    {
        var result = _owner.Text.FinishText( keep: true, exit: true );
        State.Notices.Tell( _owner.UiText.ChromeNotices.PassingThroughDrawToDrawAgain );

        return result;
    }

    /// <summary>
    /// The one way out of passthrough, however it ends: drawing stops, text is kept, held keys are forgotten. Leaving the chrome mode calls it.
    /// </summary>
    internal Outcome Leave( )
    {
        Change( DrawingEvent.Leave );
        var result = _owner.Text.FinishText( keep: true, exit: true );
        result = result.Combine( _owner.TemporaryEraser.EndChoice( restore: true ) );
        _owner.ForgetHeldInput( );
        _ownedInput = false;
        _gestureElsewhere = false;
        Tools.Leave( );

        return result;
    }

    /// <summary>
    /// Ends passthrough once input could no longer reach what shows, and hands held keys back when the overlay stops owning input: the
    /// runtime checks after every input, command, mode change and resize, and whenever a modal surface opens. A notice just given by what
    /// ended it stays, with the change added. What leaving tells the App, such as the cancellation of a cut still copying the text it
    /// finishes, waits for the change to return it, through <see cref="WithLeft"/>.
    /// </summary>
    internal void SettlePassthrough( )
    {
        if ( !LightMode )
        {
            return;
        }

        if ( PassthroughRefusal( ) is null )
        {
            SettleOwnership( );

            return;
        }

        var notice = State.Notices.Text;
        var kind = State.Notices.Kind;
        _left = _left.Combine( _owner.Chrome.LeaveChromeMode( null ) );
        var text = _owner.UiText.ChromeNotices;
        if ( notice is null || kind == NoticeKind.Passthrough )
        {
            if ( State.Config.Passthrough.Notice )
            {
                State.Notices.Tell( text.PassthroughOff, NoticeKind.Passthrough );
            }
            else if ( kind == NoticeKind.Passthrough )
            {
                State.Notices.Clear( );
            }

            return;
        }

        State.Notices.Tell( text.LeftPassthrough( notice ), NoticeKind.Passthrough );
    }

    /// <summary>
    /// Adds what ending passthrough by itself tells the App to <paramref name="result"/>, once. With nothing waiting it returns
    /// <paramref name="result"/> as it is, so every entry point can ask without allocating.
    /// </summary>
    internal Outcome WithLeft( Outcome result )
    {
        var left = _left;
        _left = Outcome.Ignored;

        return result.Combine( left );
    }

    /// <summary>
    /// Input goes back to the desktop: keys held now will be released there, so they are forgotten before the frame that gives the keyboard
    /// away, and a quick off-and-on cannot leave one latched.
    /// </summary>
    private void SettleOwnership( )
    {
        SettleStroke( );
        if ( !_owner.Canvas.HasGesture )
        {
            _gestureElsewhere = false;
        }

        var owns = OwnsInput;
        if ( _ownedInput && !owns )
        {
            _owner.ForgetHeldInput( );
        }

        _ownedInput = owns;
    }

    /// <summary>Ends an expired hold before the keyboard can give that request ownership of input.</summary>
    internal Outcome KeyboardEntered( long timestamp )
    {
        if ( State.KeyboardFocused || _arm is not DrawingArm.Held { FocusDeadline: { } deadline } held || timestamp < deadline )
        {
            return Outcome.Ignored;
        }

        return ReleaseDrawing( held.Generation );
    }

    /// <summary>
    /// The keyboard leaves the overlay: a held request that had it can no longer be sure to see its release, as when the session locks or
    /// another surface takes the keyboard, so it ends.
    /// </summary>
    internal Outcome KeyboardLeft( ) => State.Drawing.Requested == DrawRequest.Held && State.KeyboardFocused
        ? ReleaseDrawing( State.Drawing.Generation )
        : Outcome.Consumed;

    /// <summary>
    /// While input passes through, the overlay acts only on its chip: a press elsewhere, a key or a scroll that arrives anyway, such as one
    /// already queued or one at the edge of the input region, is dropped rather than drawing or changing the scene under the desktop's input.
    /// A press on another of the overlay's monitors, which the runtime sends only where the toolbar stays and the press may draw, draws there.
    /// </summary>
    internal bool DropsInPassthrough( InputEvent input ) => (Question.ChipOnly || PassingThrough) &&
                                                            input switch
                                                            {
                                                                KeyEvent or TextCommit or TextPreedit or Scrolled => true,
                                                                PointerButton button when MouseShortcuts.IsShortcutButton( button.Button ) => true,
                                                                PointerButton { Pressed: true } button => IsDroppedPress( button.Position ),
                                                                _ => false
                                                            };

    /// <summary>A press on this monitor away from the chip; a press on another monitor is not this monitor's input to pass through.</summary>
    private bool IsDroppedPress( Point2 position ) => (Question.ChipOnly || !IsOnAnotherMonitor( position )) && ChipArea?.Contains( position ) != true;

    /// <summary>Whether a point lies beyond this monitor's surface, where only a press on another of the overlay's monitors arrives.</summary>
    private bool IsOnAnotherMonitor( Point2 position ) =>
        !new Rect2( 0, 0, State.Viewport.Size.Width, State.Viewport.Size.Height ).Contains( position );

    /// <summary>
    /// A press arrives from another monitor while this one passes input through: the gesture it starts draws there without taking this
    /// monitor's keyboard or input region.
    /// </summary>
    internal void ObservePressElsewhere( InputEvent input )
    {
        if ( PassingThrough && input is PointerButton { Pressed: true, Button: MouseButton.Left } button && IsOnAnotherMonitor( button.Position ) )
        {
            _gestureElsewhere = true;
        }
    }

    private string? PassthroughRefusal( ) =>
        !Supported ? _owner.UiText.ChromeNotices.PassthroughNeedsALayerShellCompositor :
        !PassthroughLayout.Fits( State.Viewport.Size, State.Config.Passthrough ) ? _owner.UiText.ChromeNotices.PassthroughNeedsRoomForItsDrawChip :
        !HasLiveDrawingBackdrop( ) ? _owner.UiText.ChromeNotices.PassthroughNeedsTheLiveDesktop :
        State.Viewport.Frozen is not null ? _owner.UiText.ChromeNotices.PassthroughNeedsTheLiveDesktopGoLiveFirst :
        State.Surfaces.Any( static surface => surface.Traits.HasFlag( SurfaceTraits.Modal ) && !IsDrawingSurface( surface ) ) ||
        HasBusyCoveringOperation( ) ? _owner.UiText.ChromeNotices.PassthroughWaitsForWhatIsUnderWayToFinish : null;

    private bool HasBusyCoveringOperation( )
    {
        for ( var index = 0; index < Covering.Length; index++ )
        {
            if ( State.Operations.IsBusy( Covering[index] ) )
            {
                return true;
            }
        }

        return false;
    }

    private bool HasLiveDrawingBackdrop( )
    {
        var document = _owner.Onboarding.SessionBeforePractice?.Document ?? State.Session.Document;

        return document.BackdropOf( document.Active ).IsLive;
    }
}
