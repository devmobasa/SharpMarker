using SharpMarker.Config;
using SharpMarker.Interaction.Menus;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Presentation;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;

namespace SharpMarker.Interaction.Commands;

/// <summary>
/// Presenter mode as the <c>overlay.presenter…</c> settings set it. What it turns on, click highlights, the input HUD and the Laser,
/// lasts while it does: leaving turns each off again unless it was chosen meanwhile, and none of it is saved. A reload while presenting
/// applies changed settings to what was not chosen meanwhile. Only a changed tool behaviour reapplies the tool; a tool choice that clears
/// the pointer counts as choosing it. On entry or a reload that changes the behaviour to LaserLocked, the lock commits typed text, discards
/// a freeform polygon draft, cancels a crop, closes the radial menu and disarms a sticky note, regardless of those choices. An unchanged
/// lock adds no Presenter-specific reload cleanup. Keyboard commands that edit the selection still work under the lock, as in Wayscriber.
/// </summary>
internal sealed class PresenterMode( InteractionRuntime owner )
{
    /// <summary>Who has the click highlights, the input HUD and the Laser, and the tool behaviour last applied; only its transitions change it.</summary>
    private PresenterSession _session = PresenterSession.Fresh;

    private AppState State => owner.State;

    private void Change( PresenterResource resource, OwnershipEvent change ) => Change( _session.After( resource, change ) );

    private void Change( PresenterToolBehavior applied ) => Change( _session.After( applied ) );

    /// <summary>The one assignment of the session, given what one of its transitions returned.</summary>
    private void Change( PresenterSession next ) => _session = next;

    /// <summary>A pointer toggle or a tool choice that clears it relinquishes Presenter mode's temporary Laser.</summary>
    internal void NotePointerChoice( )
    {
        if ( State.ChromeMode != ChromeMode.Presenter )
        {
            return;
        }

        Change( PresenterResource.Laser, OwnershipEvent.Chosen );
    }

    /// <summary>A reload keeps Presenter mode's temporary rings until its authored or explicit choice enables them independently.</summary>
    internal void ConfigureClicks( bool enabled )
    {
        if ( enabled )
        {
            Change( PresenterResource.Clicks, OwnershipEvent.Released );
        }

        owner.Canvas.Presentation.SetClicks( enabled || _session.Clicks == Ownership.Presenter );
    }

    /// <summary>A reload keeps the input HUD Presenter mode turned on until its authored or explicit choice turns it on independently.</summary>
    internal void ConfigureInputHud( bool enabled )
    {
        if ( enabled )
        {
            Change( PresenterResource.Hud, OwnershipEvent.Released );
        }

        var on = enabled || _session.Hud == Ownership.Presenter;
        if ( owner.InputHud.On != on )
        {
            owner.InputHud.On = on;
        }
    }

    /// <summary>Click highlights turned off or on by hand: Presenter mode no longer owns them, and a reload or its end leaves them as chosen.</summary>
    internal void ChoseClicks( )
    {
        Change( PresenterResource.Clicks, OwnershipEvent.Chosen );
    }

    /// <summary>The input HUD turned off or on by hand: Presenter mode no longer owns it, and a reload or its end leaves it as chosen.</summary>
    internal void ChoseHud( )
    {
        Change( PresenterResource.Hud, OwnershipEvent.Chosen );
    }

    /// <summary>
    /// Presenter mode hides the chrome its <c>overlay.presenter…</c> settings name, the toolbar and the status line by default, and closes
    /// open menus and panels, help among them unless it is kept. It turns click highlights on, and the input HUD and the Laser as
    /// configured; by default the tool stays as it is, so laser, spotlight and drawing all work while presenting. Choosing it in Focus mode
    /// switches to it. On entry, the locked behaviour commits typed text, discards a freeform polygon draft, cancels a crop, closes the
    /// radial menu and disarms a sticky note, even when a pointer is already on. Keyboard commands that edit the selection still work.
    /// </summary>
    internal Outcome Toggle( )
    {
        var options = State.Config.Overlay;
        if ( State.ChromeMode == ChromeMode.Presenter )
        {
            return owner.Chrome.LeaveChromeMode( Notice( owner.UiText.ChromeNotices.PresenterModeOff ) );
        }

        var prepared = owner.Chrome.PrepareForChromeMode( );
        ForgetChoices( );
        owner.Chrome.StartPresenterTimer( );
        var result = ApplyOptions( options );
        SurfaceId? help = options.PresenterCloseHelp ? null : new( SurfaceNames.Help );
        var name = owner.UiText.ChromeNotices.PresenterMode;
        var exit = owner.UiText.Feedback.Exit;

        var entered = owner.Chrome.EnterChromeMode( ChromeMode.Presenter, name, CommandNames.TogglePresenterMode, exit, help, options.PresenterNotice );

        return prepared
            .Combine( result )
            .Combine( entered );
    }

    internal Func<Outcome> SaveForQuestion( )
    {
        var session = _session;
        var restoreTimer = owner.Timer.SaveForQuestion( );

        return ( ) =>
        {
            Change( session );
            restoreTimer( );

            var name = owner.UiText.ChromeNotices.PresenterMode;

            return owner.Chrome.EnterChromeMode( ChromeMode.Presenter, name, CommandNames.TogglePresenterMode, tell: false );
        };
    }

    /// <summary>
    /// A reload while presenting brings click highlights, the input HUD and the Laser in line with changed settings: on where a setting now
    /// turns them on, off again where it no longer does and Presenter mode had turned them on. Only a changed tool behaviour reapplies the
    /// tool. A tool choice that clears the pointer counts as choosing it by hand; that choice stays. A change to LaserLocked commits typed
    /// text, discards a freeform polygon draft, cancels a crop, closes the radial menu and disarms a sticky note. A reload that leaves the
    /// lock unchanged does nothing Presenter-specific; keyboard commands that edit the selection still work under the lock, as in Wayscriber.
    /// </summary>
    internal Outcome Reconcile( )
    {
        if ( State.ChromeMode != ChromeMode.Presenter )
        {
            return Outcome.Ignored;
        }

        return ApplyOptions( State.Config.Overlay );
    }

    /// <summary>Presenter mode's own notice, which <c>overlay.presenterNotice</c> can turn off.</summary>
    internal string? Notice( string notice ) => State.Config.Overlay.PresenterNotice ? notice : null;

    /// <summary>
    /// Turns on what the settings ask for and is off, and turns off what Presenter mode turned on that they no longer ask for. The locked Laser
    /// closes the radial menu, disarms a sticky note and ends drafts when it turns on, on entry or a reload that changes the behaviour to
    /// LaserLocked, independently of hand choices: typed text is committed, a freeform polygon draft discarded and an image crop canceled.
    /// A reload with the lock unchanged does nothing Presenter-specific. Keyboard commands that edit the selection still work under the lock,
    /// as in Wayscriber. Only a changed tool behaviour reapplies the tool or pointer.
    /// </summary>
    private Outcome ApplyOptions( PresentationConfig options )
    {
        var result = Outcome.Consumed;
        if ( ShouldEndPresenterDrafts( options.PresenterToolBehavior ) )
        {
            State.Surfaces.Remove( RadialMenuSurface.SurfaceId );
            result = result.Combine( owner.EndInProgress( InProgress.All, "Presenter tool locked" ) );
            State.StickyNoteMode = false;
        }

        if ( _session.Clicks != Ownership.Chosen && options.PresenterClickHighlights != (_session.Clicks == Ownership.Presenter) )
        {
            SetPresenterClicks( options.PresenterClickHighlights );
        }

        if ( _session.Hud != Ownership.Chosen && options.PresenterInputHud != (_session.Hud == Ownership.Presenter) )
        {
            SetPresenterHud( options.PresenterInputHud );
        }

        var changed = _session.Applied != options.PresenterToolBehavior;
        Change( options.PresenterToolBehavior );
        if ( changed && _session.Laser != Ownership.Chosen )
        {
            result = result.Combine( PresenterTool( options.PresenterToolBehavior ) );
        }

        return result;
    }

    /// <summary>Drafts end only when the lock turns on, on entry or a reload that changes the behaviour to LaserLocked.</summary>
    private bool ShouldEndPresenterDrafts( PresenterToolBehavior behavior ) =>
        behavior == PresenterToolBehavior.LaserLocked && _session.Applied != PresenterToolBehavior.LaserLocked;

    private void SetPresenterClicks( bool wanted )
    {
        var presentation = owner.Canvas.Presentation;
        if ( wanted && !presentation.Clicks )
        {
            presentation.ToggleClicks( );
            Change( PresenterResource.Clicks, OwnershipEvent.TurnedOn );
        }
        else if ( !wanted && _session.Clicks == Ownership.Presenter )
        {
            presentation.SetClicks( false );
            Change( PresenterResource.Clicks, OwnershipEvent.Released );
        }
    }

    private void SetPresenterHud( bool wanted )
    {
        if ( wanted && !owner.InputHud.On )
        {
            owner.InputHud.On = true;
            Change( PresenterResource.Hud, OwnershipEvent.TurnedOn );
        }
        else if ( !wanted && _session.Hud == Ownership.Presenter )
        {
            owner.InputHud.On = false;
            Change( PresenterResource.Hud, OwnershipEvent.Released );
        }
    }

    /// <summary>
    /// The Laser comes on for both Laser behaviours, as the Laser key would turn it on, unless a presentation pointer is already on.
    /// With Keep, a Laser Presenter mode turned on goes again. Entry always applies this behaviour; a reload only
    /// applies it when it changed and no pointer or pointer-clearing tool was chosen by hand. Turning the Laser on commits an open text or
    /// sticky-note editor before the pointer command runs.
    /// </summary>
    private Outcome PresenterTool( PresenterToolBehavior behavior )
    {
        if ( behavior == PresenterToolBehavior.Keep )
        {
            EndPresenterLaser( );

            return Outcome.Consumed;
        }

        if ( HoldToWaitFor( behavior ) is { } held )
        {
            // A held eraser keeps its hold and its tool; the Laser comes with what it brings back, unless a pointer was on already.
            ReturnLaserAfterHold( held );

            return Outcome.Consumed;
        }

        if ( owner.Canvas.Presentation.Mode != PresentationMode.None )
        {
            return Outcome.Consumed;
        }

        return TurnLaserOn( );
    }

    /// <summary>
    /// Turns Presenter mode's Laser on as the Laser key would, committing an open text or sticky-note editor first, also when a held eraser
    /// that kept the Laser ends before it took over.
    /// </summary>
    internal Outcome TurnLaserOn( )
    {
        var result = owner.Text.FinishText( keep: true, exit: false );
        result = result.Combine( owner.Chrome.TogglePointer( PresentationMode.Laser ) );
        Change( PresenterResource.Laser, OwnershipEvent.TurnedOn );

        return result;
    }

    /// <summary>
    /// What a held eraser brings back, when the Laser waits for it: one that has taken over, or, unless the Laser is locked, one that waits
    /// for a contact to end. The lock never lets a waiting eraser take over, so its Laser comes on at once instead.
    /// </summary>
    private PresentationMode? HoldToWaitFor( PresenterToolBehavior behavior ) =>
        behavior == PresenterToolBehavior.LaserLocked ? owner.TemporaryEraser.HeldMode : owner.TemporaryEraser.ModeAfterHold;

    private void ReturnLaserAfterHold( PresentationMode held )
    {
        if ( held != PresentationMode.None )
        {
            return;
        }

        owner.TemporaryEraser.RestoreAfter( PresentationMode.Laser );
        Change( PresenterResource.Laser, OwnershipEvent.TurnedOn );
    }

    /// <summary>
    /// The Laser Presenter mode turned on goes, and a held eraser forgets it, so that releasing the eraser does not bring it back after
    /// Presenter mode.
    /// </summary>
    private void EndPresenterLaser( )
    {
        if ( _session.Laser != Ownership.Presenter )
        {
            return;
        }

        if ( owner.Canvas.Presentation.Mode == PresentationMode.Laser )
        {
            owner.Canvas.Presentation.ClearMode( );
        }

        owner.TemporaryEraser.Forget( PresentationMode.Laser );
        Change( PresenterResource.Laser, OwnershipEvent.Released );
    }

    /// <summary>Turns off what Presenter mode turned on and nothing has turned off or on since.</summary>
    internal void EndChoices( )
    {
        if ( _session.Clicks == Ownership.Presenter && owner.Canvas.Presentation.Clicks )
        {
            owner.Canvas.Presentation.ToggleClicks( );
        }

        if ( _session.Hud == Ownership.Presenter && owner.InputHud.On )
        {
            owner.InputHud.On = false;
        }

        EndPresenterLaser( );
    }

    /// <summary>Entering or leaving Presenter mode starts a fresh session: nothing turned on or chosen, and no behaviour applied.</summary>
    internal void ForgetChoices( ) => Change( _session.Reset( ) );
}
