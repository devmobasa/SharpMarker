namespace SharpMarker.Interaction.Runtime.Host;

/// <summary>
/// A toolbar kept on one monitor: each showing across monitors starts there, and the toolbar and keyboard no longer follow the pointer or a
/// click elsewhere. Next and Previous monitor still move them; a monitor that keeps the toolbar and comes back takes it back.
/// </summary>
public sealed partial class MonitorPolicy<THost>
{
    /// <summary>The monitor that keeps the toolbar joined the showing again, so the toolbar goes back there once it can.</summary>
    private bool _returnToPinned;

    /// <summary>
    /// The toolbar stays on its monitor, so a finger or pen on another monitor draws there where a stroke may, rather than asking for the
    /// toolbar: a monitor taking part keeps it, or, as a pinned one does, its own monitor is zoomed or frozen.
    /// </summary>
    public bool KeepsToolbar => PinnedHost is not null || controller.IsZoomedOrFrozen;

    /// <summary>The host of the monitor that keeps the toolbar, while that monitor takes part.</summary>
    private THost? PinnedHost
    {
        get
        {
            if ( _toolbarRole is not { } role )
            {
                return null;
            }

            if ( RoleOf( Toolbar ) == role )
            {
                return Toolbar;
            }

            foreach ( var host in _others )
            {
                if ( RoleOf( host ) == role )
                {
                    return host;
                }
            }

            return null;
        }
    }

    /// <summary>
    /// The output a showing across monitors starts on, by its registry id: the one that keeps the toolbar, else the one asked for while it
    /// takes part, else the first taking part.
    /// </summary>
    /// <param name="across">The outputs taking part, in the order the display owner lists them; never empty.</param>
    public uint StartingOutput( IReadOnlyList<uint> across, uint? asked )
    {
        for ( var index = 0; index < across.Count; index++ )
        {
            if ( IsPinnedOutput( across[index] ) )
            {
                return across[index];
            }
        }

        return asked is { } output && across.Contains( output ) ? output : across[0];
    }

    /// <summary>A monitor joins the showing; if it keeps the toolbar, the toolbar goes back there once it can.</summary>
    public void ReturnWhenPinned( uint joining )
    {
        if ( IsPinnedOutput( joining ) )
        {
            _returnToPinned = true;
        }
    }

    /// <summary>Whether an output, by its registry id for this connection, matched the role that keeps the toolbar.</summary>
    private bool IsPinnedOutput( uint output ) => _toolbarRole is { } role && _roles.TryGetValue( output, out var matched ) && matched == role;

    /// <summary>
    /// The toolbar stays where it is: the pointer is not followed, and a press elsewhere moves nothing, except on a monitor that shows
    /// another page, which could not be drawn on at all otherwise: a click, finger or pen tip there brings the toolbar, as Next and Previous
    /// monitor do. Once the monitor that keeps the toolbar has come back and shown its first frame, the toolbar goes back there.
    /// </summary>
    private THost? KeepPinnedToolbar( THost pinned, (THost Host, bool Touched)? pressed )
    {
        _following = null;
        _pressedOn = null;
        if ( IsReturningTo( pinned ) )
        {
            _returnToPinned = false;

            return pinned;
        }

        return pressed is { Touched: true } press && IsAnotherPageToDrawOn( press.Host ) ? press.Host : null;
    }

    /// <summary>Another monitor that shows a page of its own, where drawing needs the toolbar there, and nothing ties the toolbar to its monitor.</summary>
    private bool IsAnotherPageToDrawOn( THost host ) => host != Toolbar && OwnPageOf( host ) is not null && !owner.IsOutputBusy;

    private bool IsReturningTo( THost pinned ) => _returnToPinned &&
                                                  pinned != Toolbar &&
                                                  pinned.Mapped &&
                                                  controller.CanFollowPointer &&
                                                  !controller.IsZoomedOrFrozen &&
                                                  !owner.IsOutputBusy;
}
