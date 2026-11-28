using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Runtime.Host;

/// <summary>
/// The monitors a showing covers and the rules they follow, on the display owner's thread. The display owner keeps a host for each
/// monitor taking part, with its surface; this keeps which host holds the toolbar and the keyboard, the order of the others and the role
/// each monitor matched, and decides where the toolbar goes, which page each monitor shows and what the others paint. Single mode has only
/// the toolbar's host.
/// </summary>
/// <typeparam name="THost">The display owner's host of one monitor.</typeparam>
/// <param name="controller">The controller whose state the rules read and whose pages they show.</param>
/// <param name="time">The clock the pointer's rest on another monitor is measured by.</param>
/// <param name="owner">Says what ties the toolbar to its monitor, and carries out what the controller answers, such as a page shown.</param>
/// <param name="pagePerMonitor">Whether each monitor keeps a page of its own; asked as it is needed, so a change applies at once.</param>
public sealed partial class MonitorPolicy<THost>( InteractionController controller, TimeProvider time, IMonitorPolicyOwner owner, Func<bool>? pagePerMonitor )
    where THost : class, IMonitorHost
{
    /// <summary>The other monitors taking part, in the order they joined; the monitor the toolbar leaves takes the place of the one it goes to.</summary>
    private readonly List<THost> _others = [];

    /// <summary>The role each output taking part matched, by its registry id for this connection.</summary>
    private readonly Dictionary<uint, string> _roles = [];

    /// <summary>The host that shows the toolbar; set once the first one opens.</summary>
    private THost? _toolbar;

    /// <summary>The role of the monitor that keeps the toolbar, as the arrangement last chose it, or null when the toolbar follows the pointer.</summary>
    private string? _toolbarRole;

    /// <summary>The host that shows the toolbar and takes the keyboard.</summary>
    public THost Toolbar => _toolbar!;

    /// <summary>The other monitors taking part; empty in Single.</summary>
    public IReadOnlyList<THost> Others => _others;

    /// <summary>The showing covers several monitors.</summary>
    public bool Across => _others.Count > 0;

    /// <summary>The showing is a shared canvas, even while only one of its monitors is connected; monitors that come back join it.</summary>
    public bool AcrossShowing { get; private set; }

    /// <summary>The monitors taking part, as the arrangement chose them; one on a showing in Single.</summary>
    public int MonitorCount => _others.Count + 1;

    /// <summary>The toolbar's host opens, before anything can ask it for a frame.</summary>
    public void Open( THost toolbar ) => _toolbar = toolbar;

    /// <summary>Another monitor takes part, after those already taking part.</summary>
    public void Join( THost host ) => _others.Add( host );

    /// <summary>The showing becomes a shared canvas, and stays one while only one of its monitors is left.</summary>
    public void ShareCanvas( ) => AcrossShowing = true;

    /// <summary>Another monitor no longer takes part; a rest of the pointer on it is forgotten.</summary>
    public void Leave( THost host )
    {
        if ( _following?.Host == host )
        {
            _following = null;
        }

        _others.Remove( host );
    }

    /// <summary>
    /// The toolbar and keyboard move to another monitor taking part; the monitor they leave takes its place among the others. A rest of the
    /// pointer on the monitor they arrive at is over, however they came: a rest is only ever on another monitor, and a deadline left on the
    /// toolbar's own would keep the owner loop waking at once. Arriving at the monitor that keeps the toolbar, however they came, is the return
    /// it may have waited for.
    /// </summary>
    public void MoveToolbarTo( THost next )
    {
        if ( _following?.Host == next )
        {
            _following = null;
        }

        if ( next == PinnedHost )
        {
            _returnToPinned = false;
        }

        _others[_others.IndexOf( next )] = Toolbar;
        _toolbar = next;
    }

    /// <summary>Where the toolbar goes when its own monitor goes away: to the monitor under the pointer, else to the first other one.</summary>
    public THost ToolbarAfterClosing( THost? pointed ) => pointed is not null && pointed != Toolbar ? pointed : _others[0];

    /// <summary>Where a host sits relative to the toolbar's, in the toolbar host's surface coordinates.</summary>
    public Vector2 PlaceOf( THost host ) => host.Origin - Toolbar.Origin;

    /// <summary>
    /// The arrangement chose again: the name of each role it matched, which that monitor's page is kept under, and perhaps another role for
    /// the toolbar.
    /// </summary>
    public void TakeArrangement( MonitorArrangement chosen )
    {
        var previousRole = _toolbar is { } previous ? RoleOf( previous ) : null;

        _roles.Clear( );
        foreach ( var taking in chosen.Monitors )
        {
            if ( taking.Role is { } role )
            {
                _roles[taking.Id] = role;
            }
        }

        _toolbarRole = chosen.ToolbarRole;
        if ( _toolbar is { } toolbar && RoleOf( toolbar ) != previousRole )
        {
            ShowOwnPage( toolbar );
        }
    }

    /// <summary>The name of the role a host's monitor matched, which its page is kept under.</summary>
    public string? RoleOf( THost host ) => host.OutputId is { } output && _roles.TryGetValue( output, out var role ) ? role : null;
}
