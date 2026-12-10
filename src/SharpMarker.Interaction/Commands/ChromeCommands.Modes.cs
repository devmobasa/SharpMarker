using SharpMarker.Config;
using SharpMarker.Interaction.Chrome;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Commands;

/// <summary>What hides the overlay's chrome: its toolbar, status line and zoom pill.</summary>
public enum ChromeMode
{
    /// <summary>The chrome shows as configured.</summary>
    None,

    /// <summary>Presenter mode: the chrome is hidden and click highlights are on.</summary>
    Presenter,

    /// <summary>Focus mode: the chrome is hidden; laser, spotlight and click highlights stay as they are.</summary>
    Focus,

    /// <summary>Passthrough: input reaches the desktop, and the chrome, which could not be used, is hidden.</summary>
    Passthrough,

    /// <summary>A screen recording: the chrome and notices are hidden, as all that shows goes in the video.</summary>
    Recording
}

/// <summary>
/// Presenter and Focus mode hide the chrome for a clean screen without changing what is configured to show, so leaving either brings back
/// exactly what showed before and nothing is saved. Notices still show, alone. A command that shows a piece of chrome leaves the mode and
/// makes sure that piece shows. Hiding the overlay leaves the mode too, so it always shows with its chrome.
/// </summary>
internal sealed partial class ChromeCommands
{
    /// <summary>
    /// Focus mode hides the chrome and closes open menus and panels, for a clean screen to record or screenshot. With no chrome showing,
    /// it shows the toolbar and the status line instead, so it always does something visible. Choosing it in Presenter mode switches to it.
    /// </summary>
    internal Outcome ToggleFocus( )
    {
        if ( State.ChromeMode == ChromeMode.Focus )
        {
            return LeaveChromeMode( _owner.UiText.ChromeNotices.FocusModeOff );
        }

        if ( State.ChromeMode == ChromeMode.None &&
             !ToolbarShown &&
             !State.StatusVisible &&
             !_owner.ChromeLayout.CornerBadgeShown &&
             !ZoomPillSurface.Wanted( State.Viewport.Size, State.Viewport.Zoom, false, State.Freeze.ChipVisible, State.ZoomPillVisible ) )
        {
            State.StatusVisible = true;
            State.Toolbar = State.Toolbar with { Visible = true, Display = ToolbarDisplay.Full };
            _owner.Toolbar.Refresh( );
            State.Notices.Tell( _owner.UiText.ChromeNotices.ToolbarAndStatusBarShown );

            return Outcome.With( new SaveToolbar( State.Toolbar ) )
                .Combine( _owner.RememberOverlay( OverlayPreference.StatusBar, State.StatusVisible ) );
        }

        var prepared = PrepareForChromeMode( );

        var entered = EnterChromeMode( ChromeMode.Focus, _owner.UiText.ChromeNotices.FocusMode, CommandNames.ToggleFocusMode, _owner.UiText.Feedback.Restore );

        return prepared.Combine( entered );
    }

    internal Outcome PrepareForChromeMode( )
    {
        var left = LeaveChromeMode( null );
        var practice = _owner.Onboarding.EndPractice( );

        return left.Combine( practice );
    }

    /// <summary>Leaves Presenter, Focus or Passthrough mode; the chrome shows as before. A null notice leaves silently.</summary>
    internal Outcome LeaveChromeMode( string? notice )
    {
        if ( State.ChromeMode == ChromeMode.None )
        {
            return Outcome.Consumed;
        }

        if ( State.ChromeMode == ChromeMode.Presenter )
        {
            _owner.Presenter.EndChoices( );
            PausePresenterTimerOnLeaving( );
        }

        var result = Outcome.Consumed;
        if ( State.ChromeMode == ChromeMode.Passthrough )
        {
            result = result.Combine( _owner.Passthrough.Leave( ) );
        }

        _owner.Presenter.ForgetChoices( );
        State.ChromeMode = ChromeMode.None;
        _owner.Toolbar.Refresh( );
        if ( notice is not null )
        {
            State.Notices.Tell( notice );
        }

        return result;
    }

    /// <summary>
    /// A recording's end brings the chrome back silently, as leaving a mode does: its stage no longer hides it, and no other mode was on
    /// while it recorded.
    /// </summary>
    internal void ShowChromeAfterRecording( )
    {
        _owner.Presenter.ForgetChoices( );
        _owner.Toolbar.Refresh( );
    }

    /// <summary>A mode hides the piece of chrome the command shows: the status line for its key, the toolbar for the toolbar's keys.</summary>
    private bool ModeTakes( string name ) => name == CommandNames.ToggleStatusBar ? State.ChromeHidesStatus : State.ChromeTakesToolbar;

    /// <summary>The toolbar shows, in full or as its Restore chip, when no mode hides it.</summary>
    private bool ToolbarShown => State.Toolbar is { Visible: true, Display: not ToolbarDisplay.Hidden };

    /// <summary>
    /// A drag the chrome holds, such as the toolbar's grip, is canceled first, so nothing hidden moves or saves. Menus and panels close,
    /// except the one <paramref name="keep"/> names. The notice, unless <paramref name="tell"/> is off, names the key that leaves: the mode's
    /// own, or else the toolbar's, which leaves it too. With a <paramref name="button"/> label, as for Presenter and Focus mode, the notice
    /// offers a button that runs <paramref name="command"/> and so leaves the mode, as Wayscriber's Exit and Restore do.
    /// </summary>
    internal Outcome EnterChromeMode( ChromeMode mode, string name, string command, string? button = null, SurfaceId? keep = null, bool tell = true )
    {
        var result = Outcome.Consumed;
        if ( Router.Captured?.Value is SurfaceNames.Toolbar or SurfaceNames.StatusBar or SurfaceNames.ZoomPill )
        {
            result = Router.CancelCapture( name );
        }

        CloseContextSurfaces( keep );

        State.ChromeMode = mode;

        _owner.Toolbar.Refresh( );

        var key = Key( command ) ?? Key( CommandNames.ToggleToolbar );
        var notice = key is null ? _owner.UiText.ChromeNotices.On( name ) : _owner.UiText.ChromeNotices.ToLeave( name, key );
        if ( !tell )
        {
            return result.Combine( Outcome.Consumed );
        }

        if ( button is null )
        {
            State.Notices.Tell( notice );
        }
        else
        {
            // Its button leaves the mode, so it goes once the mode ends, however it ends.
            _owner.Offer( SurfaceNames.ChromeModeToast, notice, _owner.CommandButton( button, command ), stands: ( ) => State.ChromeMode == mode );
        }

        return result.Combine( Outcome.Consumed );
    }

    private string? Key( string command ) => Commands
        .Bindings( Commands.Get( command )
            .Id )
        .Select( binding => binding.Display )
        .FirstOrDefault( );

    /// <summary>
    /// A command that shows a piece of chrome, given while a mode hides it, leaves the mode instead, and the piece it names shows even if
    /// it was hidden before: the status line, or the toolbar in full. Focus toolbar then runs as usual, showing the toolbar and focusing
    /// it and preserving the effects of leaving. With the toolbar disabled in the configuration, leaving is all a toolbar key does.
    /// Returns null when no mode hides the piece, so the command runs as usual, as the status line's key does in Presenter mode set to keep it.
    /// </summary>
    private Outcome? ChromeCommandInMode( string name )
    {
        if ( !ModeTakes( name ) )
        {
            return null;
        }

        var text = _owner.UiText.ChromeNotices;
        var notice = State.ChromeMode == ChromeMode.Presenter ? _owner.Presenter.Notice( text.PresenterModeOff ) : text.FocusModeOff;
        var left = LeaveChromeMode( notice );
        if ( name == CommandNames.ToggleStatusBar )
        {
            State.StatusVisible = true;

            return left.Combine( _owner.RememberOverlay( OverlayPreference.StatusBar, State.StatusVisible ) );
        }

        if ( name == CommandNames.FocusToolbar && State.Config.Toolbar.Enabled )
        {
            return left.Combine( FocusToolbar( ) );
        }

        if ( State.Toolbar is { Visible: true, Display: ToolbarDisplay.Full } || !State.Config.Toolbar.Enabled )
        {
            return left;
        }

        State.Toolbar = State.Toolbar with { Visible = true, Display = ToolbarDisplay.Full };
        _owner.Toolbar.Refresh( );

        return left.Combine( Outcome.With( new SaveToolbar( State.Toolbar ) ) );
    }
}
