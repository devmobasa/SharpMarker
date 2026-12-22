using System.Collections.Immutable;
using global::Wayland;
using Microsoft.Extensions.Logging;
using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.Rendering;

namespace SharpMarker.Platform.Wayland;

/// <summary>
/// The monitors a showing covers, on the owner thread: one host per monitor taking part over the one controller, with its surface, input
/// claims and snapshots of the outputs. The host the toolbar and keyboard use is <see cref="Toolbar"/>; the controller works in its surface's
/// coordinates, and every other host shows its own part of the same canvas. Where the toolbar goes, which page each monitor shows and what
/// the others paint are the <see cref="Policy"/>'s to decide, from what the seat and the outputs report. Single mode has only the toolbar's
/// host.
/// </summary>
/// <param name="layerShell">The showing uses layer-shell, which a showing across several monitors needs.</param>
internal sealed partial class MonitorSpan( WaylandConnection connection, InteractionController controller, WaylandRuntimeOptions options, bool layerShell,
    TimeProvider time, ILogger logger, IMonitorSpanOwner owner )
{
    /// <summary>Which host holds the toolbar and the keyboard, the other monitors taking part in order, their roles and their pages.</summary>
    private readonly MonitorPolicy<OverlayHost> _policy = new( controller, time, owner, options.PagePerMonitor );

    /// <summary>Hosts whose monitor went away, kept until the connection closes so the compositor can release their buffers.</summary>
    private readonly List<OverlayHost> _departed = [];

    /// <summary>The seat whose pointer the toolbar follows; set with the first host.</summary>
    private SeatInput? _seat;

    /// <summary>Makes each further host's composer, with the same images, fonts and failure reports as the first.</summary>
    private Func<FrameComposer>? _newComposer;

    /// <summary>The rules the hosts follow: where the toolbar is, the page each monitor shows and what the other monitors paint.</summary>
    internal MonitorPolicy<OverlayHost> Policy => _policy;

    /// <summary>The host that shows the toolbar and takes the keyboard.</summary>
    internal OverlayHost Toolbar => _policy.Toolbar;

    /// <summary>The other monitors taking part.</summary>
    internal IReadOnlyList<OverlayHost> Mirrors => _policy.Others;

    /// <summary>Every host, the one with the toolbar first.</summary>
    internal MonitorHosts Hosts => new( Toolbar, Mirrors );

    /// <summary>Every host still holding chains: those taking part and those whose monitor went away.</summary>
    internal IEnumerable<OverlayHost> HostsWithChains => Hosts.Concat( _departed );

    /// <summary>The showing covers several monitors.</summary>
    internal bool Across => _policy.Across;

    /// <summary>The showing is a shared canvas, even while only one of its monitors is connected.</summary>
    internal bool AcrossShowing => _policy.AcrossShowing;

    /// <summary>The monitors taking part, as the arrangement chose them; one on a showing in Single.</summary>
    internal int MonitorCount => _policy.MonitorCount;

    /// <summary>The controller's surface offset: the toolbar's host's on a shared canvas, zero on one monitor.</summary>
    internal Vector2 ActiveOffset => AcrossShowing ? SurfaceOffsetOf( Toolbar ) : default;

    private SeatInput Seat => _seat!;

    /// <summary>Where the session's canvas sits in the desktop layout; until it is anchored, at the toolbar's monitor.</summary>
    private Point2 Anchor => controller.CanvasAnchor ?? OriginOf( Toolbar );

    /// <summary>
    /// The outputs the arrangement chooses for this showing, perhaps only one while the others are disconnected, or null for Single, when
    /// several monitors are off or need layer-shell.
    /// </summary>
    internal WaylandConnection.OutputHost[]? Arrange( WaylandConnection.OutputHost[] outputs )
    {
        RememberTopology( );
        if ( options.Arrange is not { } arrange || !layerShell )
        {
            return null;
        }

        var monitors = Describe( outputs );
        if ( arrange( monitors ) is not { } chosen )
        {
            return null;
        }

        _policy.TakeArrangement( chosen );
        var taking = outputs
            .Where( output => IsTaking( chosen, output ) )
            .ToArray( );

        return taking;
    }

    /// <summary>The output called <paramref name="name"/>, or the only one when no name is asked for; null when the compositor chooses.</summary>
    internal static WaylandConnection.OutputHost? Asked( WaylandConnection.OutputHost[] outputs, string? name )
    {
        if ( name is not null )
        {
            return outputs.FirstOrDefault( output => output.Committed?.Name == name );
        }

        return outputs.Length == 1 ? outputs[0] : null;
    }

    /// <summary>
    /// Where a showing across monitors starts, as the policy chooses among the outputs taking part; a showing on one monitor starts where it
    /// was asked for.
    /// </summary>
    internal WaylandConnection.OutputHost? ToolbarOutput( WaylandConnection.OutputHost[]? across, WaylandConnection.OutputHost? asked )
    {
        if ( across is not { Length: > 0 } )
        {
            return asked;
        }

        var starting = _policy.StartingOutput( Array.ConvertAll( across, output => output.GlobalId ), asked?.GlobalId );

        return Array.Find( across, output => output.GlobalId == starting );
    }

    /// <summary>The toolbar's host opens, before anything can ask it for a frame.</summary>
    internal void Open( OverlayHost toolbar )
    {
        _policy.Open( toolbar );
        Watch( toolbar );
    }

    /// <summary>
    /// The toolbar follows <paramref name="seat"/>, and further hosts get their composers from <paramref name="newComposer"/>. A showing across
    /// several monitors then opens a host on each other monitor taking part, from <paramref name="across"/>.
    /// </summary>
    internal void Start( SeatInput seat, Func<FrameComposer> newComposer, WaylandConnection.OutputHost[]? across )
    {
        _seat = seat;
        _newComposer = newComposer;
        if ( across is not null )
        {
            StartAcross( across );
        }
    }

    /// <summary>
    /// A host's surface asks for a frame when it changes. When it drops its frame (unmapped for a dialog, after a terminal focus loss, or
    /// disposed) the host shows nothing until its next commit, and a capture restore is settled when it was the toolbar's frame.
    /// </summary>
    internal void Watch( OverlayHost host )
    {
        var surface = host.Surface;
        surface.Changed += owner.RequestFrame;
        surface.Abandoned += ( ) =>
        {
            if ( !ReferenceEquals( surface, host.Surface ) )
            {
                return;
            }

            host.Take( HostFrameEvent.Unmapped );

            // The callback is its own host's, whichever monitor holds the toolbar now.
            if ( host == Toolbar )
            {
                owner.ToolbarFrameAbandoned( );
            }
        };
    }

    /// <summary>A host's output's place in the desktop layout, in logical pixels; the origin while its output's geometry is unknown.</summary>
    internal static Point2 OriginOf( OverlayHost host ) => host.Surface.CaptureOutput?.Logical is { } logical ? new( logical.X, logical.Y ) : default;

    /// <summary>Where a host's surface sits on the shared canvas.</summary>
    private Vector2 SurfaceOffsetOf( OverlayHost host ) => OriginOf( host ) - Anchor;

    /// <summary>Where one of the overlay's surfaces sits relative to the toolbar's, for the seat; null for any other surface.</summary>
    private Vector2? PlaceOf( WlSurface surface ) => HostOf( surface ) is { } host ? _policy.PlaceOf( host ) : null;

    /// <summary>Whether a press on another of the overlay's surfaces may act now, for the seat.</summary>
    private bool MayPressElsewhere( WlSurface surface, MouseButton button ) => _policy.MayPressOn( HostOf( surface ), button, Seat.KeepsToolbar );

    private OverlayHost? HostOf( WlSurface surface )
    {
        foreach ( var host in Hosts )
        {
            if ( host.Surface.Surface == surface )
            {
                return host;
            }
        }

        return null;
    }

    private bool IsJoining( MonitorArrangement chosen, WaylandConnection.OutputHost output ) =>
        IsTaking( chosen, output ) && !Hosts.Any( host => host.Surface.CaptureHost == output );

    private WaylandConnection.OutputHost[] JoiningOutputs( MonitorArrangement chosen, WaylandConnection.OutputHost[] outputs ) => outputs
        .Where( output => IsJoining( chosen, output ) )
        .ToArray( );

    /// <summary>The arrangement gives the output a role and its geometry is known.</summary>
    private static bool IsTaking( MonitorArrangement chosen, WaylandConnection.OutputHost output ) =>
        output.Committed?.Logical is not null && chosen.Monitors.Any( taking => taking.Id == output.GlobalId );

    private static ImmutableArray<ConnectedMonitor> Describe( IEnumerable<WaylandConnection.OutputHost> outputs ) =>
    [
        .. outputs
            .Where( output => output.Committed?.Logical is not null )
            .Select( output => new ConnectedMonitor( output.GlobalId, output.Committed!.Name, output.Make, output.Model, Logical( output ) ) )
    ];

    private static Rect2 Logical( WaylandConnection.OutputHost output )
    {
        var logical = output.Committed!.Logical!.Value;

        return new( logical.X, logical.Y, logical.X + logical.Width, logical.Y + logical.Height );
    }

    /// <summary>
    /// Opens a host on each other monitor taking part, lets the seat place their surfaces, and anchors a canvas shown across several monitors
    /// for the first time at the monitor it opened on.
    /// </summary>
    private void StartAcross( IEnumerable<WaylandConnection.OutputHost> outputs )
    {
        foreach ( var output in outputs )
        {
            if ( !ReferenceEquals( output, Toolbar.Surface.CaptureHost ) )
            {
                _policy.Join( CreateMirror( output ) );
            }
        }

        _policy.ShareCanvas( );
        controller.AnchorCanvas( OriginOf( Toolbar ) );
        _policy.ShowOwnPage( Toolbar );
        RememberLayout( );
        Seat.UsePlaces( PlaceOf, MayPressElsewhere, _policy.PageEdgeOn, PlacePenPress );
    }

    /// <summary>
    /// A host for another monitor: its own surface, which never asks for the keyboard until the toolbar moves there, and its own composer.
    /// A newly mapped surface that may take the keyboard takes it, so this one gives it up before its first buffer.
    /// </summary>
    private OverlayHost CreateMirror( WaylandConnection.OutputHost output )
    {
        var surface = new OverlaySurface( connection, output, owner.CreateShell( ), logger, time );
        surface.Keyboard( OverlayKeyboard.None );
        surface.ConfigurePacing( options.FrameCallbacks );

        var host = new OverlayHost( surface, _newComposer!( ) );
        Watch( host );
        if ( options.Fractional )
        {
            host.Fractional = connection.FractionalScales!.GetFractionalScale( surface.Surface );
            host.Fractional.Events = new FractionalScaleEvents( host, owner.RequestFrame );
            host.ScaleViewport = connection.Viewporter!.GetViewport( surface.Surface );
        }

        return host;
    }

    /// <summary>
    /// Monitors that went away close their hosts; if the toolbar's went, it moves to the monitor under the pointer or the first one left.
    /// Returns false when no monitor is left, which ends the showing.
    /// </summary>
    internal bool DepartClosed( )
    {
        var mirrors = Mirrors;
        for ( var index = mirrors.Count - 1; index >= 0; index-- )
        {
            var host = mirrors[index];
            if ( host.Surface.Closed )
            {
                Depart( host );
                _policy.Leave( host );
            }
        }

        if ( !Toolbar.Surface.Closed || mirrors.Count == 0 )
        {
            return !Toolbar.Surface.Closed;
        }

        var pointed = Seat.Mouse.Surface is { } surface ? HostOf( surface ) : null;
        var closed = Toolbar;
        Activate( _policy.ToolbarAfterClosing( pointed ) );
        _policy.Leave( closed );
        Depart( closed );

        return true;
    }

    /// <summary>A departed monitor's surface goes at once and its buffers are retired; the rest goes once the compositor releases them.</summary>
    private void Depart( OverlayHost host )
    {
        Seat.Mouse.SurfaceGone( host.Surface.Surface );
        host.Surface.Frames.Abandon( );
        host.DestroyFeedbacks( );
        host.DestroyScaleObjects( );
        host.RetireBuffers( );
        host.Surface.Dispose( );
        _departed.Add( host );
        owner.RequestFrame( );
    }

    /// <summary>Departed hosts whose buffers the compositor has released give back their composers' caches.</summary>
    internal void ReleaseDeparted( )
    {
        for ( var index = _departed.Count - 1; index >= 0; index-- )
        {
            var host = _departed[index];
            host.Retired.RemoveAll( chain => chain.Released );
            if ( host.Retired.Count == 0 )
            {
                host.Composer.Dispose( );
                _departed.RemoveAt( index );
            }
        }
    }

    /// <summary>
    /// A monitor connected or settled during the showing joins it when the arrangement gives it a role; others are left out. The showing
    /// stays a shared canvas while one monitor is left, so a monitor that comes back joins again.
    /// </summary>
    internal void JoinNewMonitors( )
    {
        if ( !AcrossShowing || options.Arrange is not { } arrange )
        {
            return;
        }

        if ( HasUnchangedTopology( ) )
        {
            return;
        }

        RememberTopology( );
        var outputs = connection.Outputs.ToArray( );
        if ( arrange( Describe( outputs ) ) is not { } chosen )
        {
            return;
        }

        var joining = JoiningOutputs( chosen, outputs );
        ReconcileHosts( chosen );
        foreach ( var output in joining )
        {
            _policy.Join( CreateMirror( output ) );
            owner.RequestFrame( );
        }

        DepartClosed( );
        _policy.TakeArrangement( chosen );
        foreach ( var output in joining )
        {
            _policy.ReturnWhenPinned( output.GlobalId );
        }
    }

    /// <summary>Retire excluded hosts and end input tied to a departing monitor or a role whose page is about to change.</summary>
    private void ReconcileHosts( MonitorArrangement chosen )
    {
        var changed = false;
        foreach ( var host in Hosts )
        {
            var output = host.Surface.CaptureHost?.GlobalId;
            var taking = chosen.Monitors.FirstOrDefault( monitor => monitor.Id == output );
            if ( taking.Id == output && taking.Role == _policy.RoleOf( host ) )
            {
                continue;
            }

            if ( !changed )
            {
                _policy.KeepActivePage( );
                owner.Perform( controller.PrepareToolbarMove( ) );
                // Resolve the view as a retarget; departure then retires a closed toolbar's physical contacts.
                Seat.CancelTouch( preserve: true );
                owner.RequestFrame( );
                changed = true;
            }

            if ( taking.Id != output )
            {
                host.Surface.Close( OverlayExitReason.OutputRemoved );
            }
        }
    }
}
