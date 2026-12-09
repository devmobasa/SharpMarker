using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Boards;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Capture;
using SharpMarker.Interaction.Chrome;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Notices;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Presentation;
using SharpMarker.Interaction.Recording;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Sessions;

namespace SharpMarker.Interaction.Runtime.Host;

internal sealed partial class InteractionRuntime
{
    private (OperationId Id, Func<UiText, string> Format)? _clipboardNotice;

    internal void ReportEditFailure( Exception error ) => EditFailed?.Invoke( error );

    /// <summary>Whether the surface a press holds is the document's, the canvas or a text being edited, rather than chrome or a panel.</summary>
    private bool OnDocument( SurfaceId id )
    {
        var surfaces = State.Surfaces.Items;
        for ( var index = 0; index < surfaces.Count; index++ )
        {
            if ( surfaces[index].Id == id )
            {
                return surfaces[index] is not IDodging &&
                       !surfaces[index]
                           .Traits.HasFlag( SurfaceTraits.Modal );
            }
        }

        return false;
    }

    internal Outcome Suspend( )
    {
        Results.EndShowing( );
        Onboarding.EndShowing( );
        var touch = TouchInput.EndShowing( );

        // Resolve waiting redactions before hiding. Revert the style preview before finishing text, so the editor keeps its own style
        // and cancellation can still restore a live editor.
        var result = Redactions
            .Fail( deliberate: true )
            .Combine( EndInProgress( InProgress.StylePreview | InProgress.ImageCrop | InProgress.Text | InProgress.Capture, "Overlay hidden" ) );

        result = result.Combine( Handle( new FocusChanged( State.Clock.Timestamp, true, true, false ) ) );
        result = result.Combine( Recording.AbandonRecordingStart( ) );

        // Presenter and Focus mode last for one showing: the next one shows the chrome, and no chip of this one.
        if ( State.ChromeMode != ChromeMode.Recording )
        {
            Chrome.LeaveChromeMode( null );
        }

        Canvas.Presentation.EndShowing( );
        InputHud.Clear( );
        result = result.Combine( Playback.Stop( tell: false ) );
        Dodges.Rest( State.Surfaces );

        // Hiding meets the tour's last goal, and what the tour saved goes out with the hide.
        Onboarding.Meet( TourGoal.Hide );
        result = Settled( result );
        SettleView( );
        foreach ( var surface in State
                     .Surfaces.Items.Where( surface => !Permanent( surface ) )
                     .ToArray( ) )
        {
            State.Surfaces.Remove( surface.Id );
        }

        // A freeze lasts for one showing: the next one starts on the live desktop, and the pixels leave memory now.
        if ( State.Freeze.HeldByUser )
        {
            State.Viewport = State.Viewport.Reset( );
        }

        var freezes = State
            .Freeze.End( )
            .Concat( State.Operations.CancelAll( OperationSlot.SessionFile, background: true ) );

        // A region picker the hide removed returns what its end tells the App, as every entry point does.
        result = result.Combine( new( true, [new ClearFrozenAsset( ), .. freezes.Select( id => ( Effect ) new CancelOperation( id ) )] ) );

        return RegionPicking.WithEnd( result.Combine( touch ) );
    }

    /// <summary>The surfaces created once with the runtime; hiding the overlay or changing scene closes everything else.</summary>
    internal static bool Permanent( ISurface surface ) => surface.Id.Value is SurfaceNames.Canvas
        or SurfaceNames.Toolbar
        or SurfaceNames.StatusBar
        or SurfaceNames.ZoomPill
        or InputHudSurface.Name
        or RecordingChipSurface.Name
        or PassthroughChipSurface.Name
        or PresenterTimerSurface.Name
        or TourCardSurface.Name
        or SurfaceNames.PlaybackGuard
        or BoardBadgeSurface.Name;

    internal void SettleView( )
    {
        Canvas.StopViewPan( );
        CanvasView.SettleView( );
    }

    internal void ChangeView( Viewport viewport )
    {
        ViewMotion.Changed( State.Viewport, viewport );
        State.Viewport = viewport;
    }

    internal Outcome CancelSlot( OperationSlot slot )
    {
        State.Operations.RequestCancel( slot );

        return new( true, [
            .. State
                .Operations.CancelRequests( slot )
                .Select( id => ( Effect ) new CancelOperation( id ) )
        ] );
    }

    internal Outcome WriteColorClipboard( string text, Func<UiText, string>? done = null, string? name = null )
    {
        var admission = State.Operations.Admit( OperationSlot.ColorCopy, UiText.Operations );
        if ( !admission.Accepted )
        {
            return Outcome.Consumed;
        }

        if ( name is not null )
        {
            State.Operations.History.Describe( admission.Id, name );
        }

        done ??= static current => current.RuntimeNotices.ColorCopied;
        _clipboardNotice = (admission.Id, done);

        return Outcome.With( new ClipboardWrite( LocalNames.TextPlain, text, admission.Id ) );
    }

    internal Outcome ReadColorClipboard( )
    {
        var admission = State.Operations.Admit( OperationSlot.ColorPaste, UiText.Operations );

        return admission.Accepted ? Outcome.With( new ColorClipboardRead( admission.Id ) ) : Outcome.Consumed;
    }

    /// <summary>
    /// How many things the user has done: presses and releases, fresh keys, wheel turns, text, focus changes, the pointer leaving and
    /// commands. Motion, time, results and a held key's repeat or release do not count, so two clicks this count finds next to each other had
    /// nothing between them.
    /// </summary>
    internal long Actions { get; private set; }

    public Outcome Handle( InputEvent input )
    {
        if ( input is TouchFrame or TouchCanceled or PointerPressRejected or TouchpadPinchEvent )
        {
            return TouchInput.Handle( input );
        }

        var touch = TouchInput.Before( input );
        if ( touch.Handled && input is KeyEvent { Key: KeyCode.Escape } )
        {
            return SettleAfterChange( touch );
        }

        if ( RuntimeInput.IsUserAction( input ) )
        {
            Actions++;
        }

        TemporaryEraser.Observe( input );
        var before = TemporaryEraser.Reconcile( );
        var result = HandleInput( input );
        var after = TemporaryEraser.Reconcile( );
        if ( before.Handled || after.Handled )
        {
            result = before
                .Combine( result )
                .Combine( after );
        }

        return SettleAfterChange( result.Combine( touch ), input is Tick );
    }

    private Outcome HandleInput( InputEvent input )
    {
        if ( input is PointerButton { Pressed: true } or KeyEvent { Pressed: true } or Scrolled or TextCommit or FocusChanged { Gained: false } )
        {
            State.Surfaces.Remove( PageTransitionSurface.SurfaceId );
        }

        NudgeSquash = null;

        if ( input is StylusProximity { Near: false } proximity )
        {
            Held.ForgetStylusTool( proximity.Tool );
        }

        var hintsChanged = HoldHints.Observe( input, CanRevealHoldHints( ) );
        ObserveFindPointer( input );
        var focused = TrackKeyboardFocus( input );
        Passthrough.ObservePressElsewhere( input );
        if ( Passthrough.DropsInPassthrough( input ) )
        {
            return Outcome.Consumed;
        }

        var hud = InputHud.Observe( input, Router.AcceptsText, State.Config.InputHud, UiText.Hud );

        // A side button is a shortcut key from here on; the chip above was made for the button. Its press and release are swallowed.
        var original = input;
        input = MouseShortcuts.AsKey( input );
        var sideButton = !ReferenceEquals( input, original );

        // The router's first row: a surface that guards the input, as a playback or the tour card's Shift+Escape, takes it before it counts.
        if ( Router.Guard( input ) is { } guarded )
        {
            return guarded;
        }

        if ( input is PointerButton { Pressed: true } )
        {
            State.Presses++;
        }

        if ( input is FocusChanged { Gained: false } )
        {
            ForgetHeldInput( );
        }

        if ( input is PointerLeft or MouseShortcutsLost )
        {
            Held.ForgetMouseShortcuts( );
        }

        // The seat's pointer leaving is a real loss; the router's own hover leaves, as onto the toolbar, never come this way.
        var gone = input is PointerLeft && Canvas.PointerGone( );

        if ( input is KeyEvent key && !TrackKey( key ) )
        {
            return Outcome.Consumed;
        }

        var result = focused.Combine( DispatchInput( input ) );
        if ( sideButton )
        {
            result = result.Combine( Outcome.Consumed );
        }

        Passthrough.ObserveDrawing( input );

        // Only a tick with a playback under way combines a step, so no other input pays for a combined outcome.
        if ( input is Tick && Playback.Running )
        {
            result = result.Combine( Playback.Tick( ) );
        }

        NudgeSquash = null;

        // A chip added for an input nothing else took, such as an unbound key, still needs a frame, as does a hover visual the pointer
        // took away in leaving and the toolbar's fade, which the gaps between its islands hold though the canvas takes their motion.
        if ( (hud || gone || hintsChanged || Toolbar.FadeHoldChanged( )) && !result.RequestsFrame )
        {
            result = result.Combine( Outcome.Consumed );
        }

        return result;
    }

    /// <summary>The keyboard's enter and leave decide whether a held drawing request owns input; a leave while it owned it ends it.</summary>
    private Outcome TrackKeyboardFocus( InputEvent input )
    {
        if ( input is not FocusChanged { Keyboard: true } focus )
        {
            return Outcome.Ignored;
        }

        var result = focus.Gained ? Passthrough.KeyboardEntered( focus.Timestamp ) : Passthrough.KeyboardLeft( );
        State.KeyboardFocusedSince = focus.Gained ? (State.KeyboardFocusedSince ?? focus.Timestamp) : null;

        return result;
    }

    /// <summary>
    /// Forgets keys held down, as when the keyboard leaves: their releases may never arrive, as while passthrough drops the keys, and a
    /// held Tab or Space would otherwise stay latched.
    /// </summary>
    internal void ForgetHeldInput( )
    {
        ViewMotion.Settle( );
        Held.Forget( );
    }

    /// <summary>
    /// Follows the key in what is held. A fresh press, which is always held, counts as a press before the surface that owns it is found; a
    /// press or a repeat names its hold, so the nudges it runs squash into one step.
    /// </summary>
    private bool TrackKey( KeyEvent key )
    {
        if ( key is { Pressed: true, Repeat: false } )
        {
            State.Presses++;
        }

        if ( !Held.Track( key, out var sequence ) )
        {
            return false;
        }

        if ( sequence is { } hold )
        {
            NudgeSquash = LocalNames.HeldKey + hold;
        }

        return true;
    }

    internal void ConfigureSessions( SessionPanelInfo info )
    {
        Sessions.Configure( info );
        ReflowSurfaces( );
    }
}

file static class LocalNames
{
    internal const string HeldKey = "held-key:";

    internal const string TextPlain = "text/plain";
}
