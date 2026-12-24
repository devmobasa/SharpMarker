using SharpMarker.Config;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Notices;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Runtime.Host;

/// <summary>
/// Result messages offer buttons in the toast slot, independently of the Info line and lasting Decision conditions.
/// </summary>
internal sealed partial class InteractionRuntime
{
    internal bool NoticeToastShown => State.Surfaces.Find<NoticeToastSurface>( ) is not null;

    /// <summary>Replaces the Result toast; the Info line and Decision card keep their slots. A false stands closes a stale toast.</summary>
    internal void Offer( string name, string message, NoticeAction action, NoticeAction? second = null, Func<bool>? stands = null )
        => Results.Offer( name, message, action, second, stands );

    /// <summary>A button that runs <paramref name="command"/> as its key would; a command that cannot run says why in the status line.</summary>
    internal NoticeAction CommandButton( string label, string command ) => new( command, label, ( ) => Execute( command ) );

    /// <summary>
    /// Names a command run from the palette in the status line for <c>overlay.paletteNoticeMs</c>, as Wayscriber's palette toast does; off
    /// by default. A notice the command tells itself replaces it, so the command's own words win.
    /// </summary>
    private void TellPaletteRun( CommandDef command )
    {
        var duration = State.Config.Overlay.PaletteNoticeMs;
        if ( duration == PaletteNoticeLimits.Off || command.Name == CommandNames.ShowLastNotice )
        {
            return;
        }

        State.Notices.Tell( Panels.RowLabel( command ) );
        State.Notices.LastsUntil( State.Clock.After( TimeSpan.FromMilliseconds( duration ) ) );
    }

    /// <summary>Closes the toast showing, whichever notice told it.</summary>
    internal void CloseToast( )
    {
        foreach ( var toast in State
                     .Surfaces.Items.OfType<NoticeToastSurface>( )
                     .ToArray( ) )
        {
            State.Surfaces.Remove( toast.Id );
        }
    }

    /// <summary>Closes the toast told under <paramref name="name"/>, as when what its button would do no longer applies.</summary>
    internal void CloseToast( string name ) => State.Surfaces.Remove( new( name ) );

    /// <summary>
    /// After a launch restored a session, says how many drawings came back on the page shown when it shows the live desktop, where they now
    /// sit over whatever is on screen, and offers Clear, which clears that page as Clear drawings does, in one undoable step: Wayscriber's
    /// restore notice. A page with a background of its own, or without drawings, stays quiet. Returns whether the notice shows.
    /// </summary>
    internal bool AnnounceRestoredDrawings( )
    {
        var count = State.Scene.Shapes.Length;
        if ( !State.Backdrop.IsLive || count == 0 )
        {
            return false;
        }

        Decisions.AnnounceDrawings( );

        return true;
    }

    /// <summary>
    /// Says why a command cannot run. Copy text from screen off the live desktop offers to go there, as Wayscriber's OCR notice does; a move
    /// to another monitor says so in its own way.
    /// </summary>
    private void TellUnavailable( string name, Availability availability )
    {
        var refusal = availability.Text ?? UiText.Refusals.Reasons[availability.Reason];
        if ( availability.Reason == RefusalReason.ToolbarDisabled )
        {
            Results.Settings( refusal, ConfiguratorFieldTarget.ToolbarEnabled );
        }
        else if ( name is CommandNames.FocusNextOutput or CommandNames.FocusPrevOutput && !State.Config.Overlay.MultiMonitor )
        {
            Results.Settings( refusal, ConfiguratorFieldTarget.MonitorSwitching );
        }
        else if ( name is CommandNames.FocusNextOutput or CommandNames.FocusPrevOutput )
        {
            TellOutputMoveRefusal( refusal );
        }
        else if ( name == CommandNames.CopyTextFromScreen && availability.Reason == RefusalReason.NotTransparent )
        {
            Offer( SurfaceNames.LiveDesktopToast, refusal, CommandButton( UiText.Feedback.LiveDesktop, CommandNames.ReturnToTransparent ),
                stands: Results.IsLiveDesktopUnavailable );
        }
        else
        {
            State.Notices.Tell( refusal );
        }
    }
}
