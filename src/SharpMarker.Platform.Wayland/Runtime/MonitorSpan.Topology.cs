using SharpMarker.Domain;

namespace SharpMarker.Platform.Wayland;

/// <summary>
/// The outputs and the hosts' places as last seen, so the owner loop's turn asks the arrangement again, or moves the controller, only when
/// the topology or the layout really changed.
/// </summary>
internal sealed partial class MonitorSpan
{
    private readonly List<OutputSnapshot> _topology = [];

    private readonly List<HostSnapshot> _layout = [];

    private Point2 _layoutAnchor;

    private bool HasUnchangedTopology( )
    {
        var index = 0;
        foreach ( var output in connection.OutputValues )
        {
            if ( output.Committed is not { Logical: not null } geometry )
            {
                continue;
            }

            var snapshot = new OutputSnapshot( output, geometry );
            if ( index >= _topology.Count || _topology[index] != snapshot )
            {
                return false;
            }

            index++;
        }

        return index == _topology.Count;
    }

    private void RememberTopology( )
    {
        _topology.Clear( );
        foreach ( var output in connection.OutputValues )
        {
            if ( output.Committed is { Logical: not null } geometry )
            {
                _topology.Add( new( output, geometry ) );
            }
        }
    }

    private bool HasUnchangedLayout( )
    {
        if ( _layoutAnchor != Anchor )
        {
            return false;
        }

        var index = 0;
        foreach ( var host in Hosts )
        {
            var snapshot = new HostSnapshot( host, OriginOf( host ), host.Surface.Size );
            if ( index >= _layout.Count || _layout[index] != snapshot )
            {
                return false;
            }

            index++;
        }

        return index == _layout.Count;
    }

    private void RememberLayout( )
    {
        _layoutAnchor = Anchor;
        _layout.Clear( );
        foreach ( var host in Hosts )
        {
            _layout.Add( new( host, OriginOf( host ), host.Surface.Size ) );
        }
    }

    private readonly record struct OutputSnapshot( WaylandConnection.OutputHost Host, OutputGeometry Geometry );

    private readonly record struct HostSnapshot( OverlayHost Host, Point2 Origin, (int Width, int Height) Size );
}
