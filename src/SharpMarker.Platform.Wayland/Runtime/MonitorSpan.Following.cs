using global::Wayland;
using SharpMarker.Domain;

namespace SharpMarker.Platform.Wayland;

/// <summary>
/// The toolbar follows the pointer to another monitor as the monitor policy decides, from what the seat reports; and the move itself.
/// </summary>
internal sealed partial class MonitorSpan
{
    internal void YieldKeyboardForWindow( )
    {
        Seat.DrawingKeyboard.Yield( );
        foreach ( var host in Hosts )
        {
            host.Surface.Keyboard( OverlayKeyboard.None );
            host.Surface.Surface.Commit( );
        }
    }

    /// <summary>
    /// The toolbar and keyboard follow the pointer, or stay on a monitor that keeps them, as the policy decides from the monitor under the
    /// pointer, whether a button is held, how often the pointer has moved and a press that went nowhere on another monitor.
    /// </summary>
    internal void FollowPointer( )
    {
        if ( !Across )
        {
            return;
        }

        // A frozen monitor keeps the toolbar as a pinned one does, so a finger or pen elsewhere draws there rather than asking for it.
        Seat.KeepsToolbar = _policy.KeepsToolbar;
        var pressed = TakePressedElsewhere( );
        var pointed = Seat.PointerSurface is { } surface ? HostOf( surface ) : null;
        if ( _policy.Follow( pointed, Seat.PointerHeld, Seat.PointerMotions, pressed ) is { } next )
        {
            Activate( next );
        }
    }

    /// <summary>The current tip frame brings the toolbar and takes its new place immediately; no pen press waits for a later owner turn.</summary>
    private Vector2? PlacePenPress( WlSurface surface )
    {
        FollowPointer( );

        return surface == Toolbar.Surface.Surface ? default( Vector2 ) : null;
    }

    /// <summary>Next and Previous monitor across several monitors move the toolbar and keyboard, left to right and around.</summary>
    internal void MoveAcross( bool next )
    {
        var target = _policy.Beside( next );
        if ( target != Toolbar )
        {
            Activate( target );
            _policy.KeepUntilPointerMoves( Seat.PointerMotions );
            controller.ReportOutputMoved( controller.State.ActiveOutputName );
        }
    }

    /// <summary>
    /// A monitor moved in the desktop layout: the controller takes its place again, which ends a stroke whose samples would otherwise be
    /// placed by two layouts. Before the first frame, painting takes the place.
    /// </summary>
    internal void FollowLayout( )
    {
        // A session loaded during the showing that has never been across several monitors is anchored where the toolbar is.
        if ( AcrossShowing )
        {
            controller.AnchorCanvas( OriginOf( Toolbar ) );
        }

        if ( !AcrossShowing || Toolbar.Buffers is null || HasUnchangedLayout( ) )
        {
            return;
        }

        TakeActivePlace( arrived: false );
        owner.RequestFrame( );
    }

    /// <summary>The other monitor a press went nowhere on, taken from the seat once, and whether it touched there or a pen only came near.</summary>
    private (OverlayHost Host, bool Touched)? TakePressedElsewhere( ) =>
        Seat.TakePressedElsewhere( ) is { } pressed && HostOf( pressed.Surface ) is { } host ? (host, pressed.Touched) : null;

    internal string? PointedOutput => Seat.PointerSurface is { } surface ? HostOf( surface )?.Surface.CaptureOutput?.Name : null;

    internal bool MoveToQuestionOutput( WaylandConnection.OutputHost output )
    {
        foreach ( var mirror in Mirrors )
        {
            if ( ReferenceEquals( mirror.Surface.CaptureHost, output ) && !mirror.Surface.Closed )
            {
                Activate( mirror );

                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Moves the toolbar and keyboard to another monitor. That monitor asks for the keyboard before the old one gives it up, so the keyboard
    /// moves without a gap; the controller then works in its surface's coordinates, and the drawing stays where it is on the canvas.
    /// </summary>
    private void Activate( OverlayHost next )
    {
        // The monitor left keeps its passthrough, and takes no input while it passes through.
        var previous = Toolbar;
        previous.PassesThrough = controller.Passthrough;

        owner.Perform( controller.PrepareToolbarMove( ) );
        _policy.ShowOwnPage( next );
        _policy.MoveToolbarTo( next );

        // The controller takes the arriving monitor's place first, which ends a freeze of the monitor left or moves a freeze of every
        // monitor along, so the passthrough it is left with is restored against its own desktop.
        TakeActivePlace( arrived: true );

        // The monitor arrived on passes through as it was left, before it asks for the keyboard; this commit applies both, whatever the
        // next frame paints.
        owner.Perform( controller.TakeMonitorPassthrough( next.PassesThrough ) );
        next.Surface.Keyboard( owner.KeyboardMode( ) );
        next.Surface.InputArea = controller.InputArea;
        next.Surface.ApplyRegions( controller.IsOpaque );
        next.Surface.Surface.Commit( );
        if ( !previous.Surface.Closed )
        {
            previous.Surface.Keyboard( OverlayKeyboard.None );
            previous.Surface.InputArea = MirrorInput( previous );
            previous.Surface.ApplyRegions( _policy.IsOpaque( previous ) );
            previous.Surface.Surface.Commit( );
        }

        Seat.Activate( next.Surface, preserveTouchSequence: !previous.Surface.Closed );
        owner.RefreshOutputs( );
        owner.SynchronizeText( );
        owner.RequestFrame( );
    }

    /// <summary>
    /// The controller takes the toolbar monitor's size and place on the canvas; a gesture under way ends, as with any resize. A freeze of every
    /// monitor follows the toolbar that has <paramref name="arrived"/> there, and ends with a layout change.
    /// </summary>
    private void TakeActivePlace( bool arrived )
    {
        Seat.TouchCoordinatesChanged( );
        RememberLayout( );
        var size = new Size2( Toolbar.Surface.Size.Width, Toolbar.Surface.Size.Height );
        owner.Perform( controller.ResizeViewport( size, ActiveOffset, arrived ? MonitorPlaceOf( Toolbar ) : null ) );
    }
}
