using System.Collections.Immutable;
using Avalonia.Threading;
using SharpMarker.Config;

namespace SharpMarker.DesktopPreview;

/// <summary>
/// Which display the drawing uses: the displays the host reports, a choice made in the controls or the profile's preferred output, the
/// single keyboard and pointer owner among their placements, and the outputs the engine is told about. The selection decides and the
/// panel places its one overlay. An owner of several drawing and passthrough windows can grow from here.
/// </summary>
internal sealed class PreviewDisplaySelection
{
    private readonly IPreviewDisplays _displayHost;

    private readonly PreviewSession _session;

    private readonly PreviewCanvas _canvas;

    private readonly Dictionary<string, uint> _monitorDiscoveryIds = new( StringComparer.OrdinalIgnoreCase );

    private IReadOnlyList<PreviewDisplay> _knownDisplays = [];

    private PreviewDisplayInput? _displayInput;

    private bool _manualDisplay;

    private string? _preferredOutput;

    internal PreviewDisplaySelection( IPreviewDisplays displayHost, PreviewSession session, PreviewCanvas canvas )
    {
        _displayHost = displayHost;
        _session = session;
        _canvas = canvas;
    }

    internal MonitorDiscovery ReadMonitorDiscovery( )
    {
        Dispatcher.UIThread.VerifyAccess( );
        if ( !_displayHost.SupportsPreferredOutput )
        {
            return new( MonitorDiscoveryProtocol.Version, false, [] );
        }

        var outputs = _displayHost.Read( )
            .Where( display => display.OutputName is not null )
            .GroupBy( display => display.OutputName!, StringComparer.OrdinalIgnoreCase )
            .Where( group => group.Count( ) == 1 )
            .Select( group => DescribeOutput( group.Key, group.Single( ) ) )
            .ToImmutableArray( );

        return new( MonitorDiscoveryProtocol.Version, true, outputs );
    }

    private ConnectedOutput DescribeOutput( string name, PreviewDisplay display )
    {
        var key = display.WindowsIdentity?.TargetId ?? name;
        if ( !_monitorDiscoveryIds.TryGetValue( key, out var id ) )
        {
            id = ( uint ) _monitorDiscoveryIds.Count + 1;
            _monitorDiscoveryIds.Add( key, id );
        }

        var description = string.Equals( name, display.Name, StringComparison.OrdinalIgnoreCase ) ? null : display.Name;

        return new( id, name, description, null, null, null, display.LayoutScale, null, false )
        {
            WindowsIdentity = display.WindowsIdentity
        };
    }

    /// <summary>Answers the display with <paramref name="id"/>, which the user chose over the preferred output; null when it is gone.</summary>
    internal PreviewDisplay? Choose( nint id, out IReadOnlyList<PreviewDisplay> displays )
    {
        displays = _displayHost.Read( );
        var selected = displays.FirstOrDefault( display => display.Id == id );
        if ( selected is not null )
        {
            _manualDisplay = true;
        }

        return selected;
    }

    /// <summary>Keeps the preferred output from the profile; answers whether it changed, so the display must be chosen again.</summary>
    internal bool Prefer( string? name )
    {
        if ( !_displayHost.SupportsPreferredOutput || SameOutputPreference( _preferredOutput, name ) )
        {
            return false;
        }

        _preferredOutput = name;

        return true;
    }

    /// <summary>
    /// Reads the displays and keeps <paramref name="current"/> while it remains, unless the preferred output now applies or
    /// <paramref name="resetSelection"/> asks to choose again; answers whether the set of displays changed since the last read.
    /// </summary>
    internal (IReadOnlyList<PreviewDisplay> Displays, PreviewDisplay? Selected, bool TopologyChanged) Refresh( PreviewDisplay? current,
        bool resetSelection )
    {
        var displays = _displayHost.Read( );
        var selected = resetSelection ? null : displays.FirstOrDefault( display => display.Id == current?.Id );
        if ( selected is null )
        {
            _manualDisplay = false;
        }

        if ( !_manualDisplay && _displayHost.SupportsPreferredOutput )
        {
            selected = _preferredOutput is { } preferred ? FindPreferredOutput( displays, preferred ) : null;
        }

        selected ??= DefaultDisplay( displays );
        var topologyChanged = !_knownDisplays.SequenceEqual( displays );
        _knownDisplays = displays;

        return (displays, selected, topologyChanged);
    }

    /// <summary>Gives input to the selected display's placement and tells the engine which output it draws on among how many.</summary>
    internal void Apply( IReadOnlyList<PreviewDisplay> displays, PreviewDisplay? selected )
    {
        ConfigureInputDisplays( displays, selected );
        ConfigureDisplayOutputs( selected, displays.Count );
    }

    private void ConfigureInputDisplays( IReadOnlyList<PreviewDisplay> displays, PreviewDisplay? selected )
    {
        if ( !_displayHost.SupportsPreferredOutput )
        {
            return;
        }

        _displayInput ??= new( );
        if ( _displayInput.Reconcile( displays ) )
        {
            _canvas.CancelInput( );
        }

        var scope = selected is null ? null : _displayInput.Output( selected.Id );
        if ( _displayInput.SelectKeyboard( scope ) )
        {
            _canvas.SetInputOutput( _displayInput, scope );
        }
    }

    private void ConfigureDisplayOutputs( PreviewDisplay? selected, int count )
    {
        if ( !_displayHost.SupportsPreferredOutput )
        {
            return;
        }

        var controller = _session.Controller;
        var name = selected?.OutputName ?? selected?.Name;
        var updateFrame = controller.State.ActiveOutputName != name || controller.State.OutputCount != count;
        // Count every output for the status label, and only the preview's single view for the monitor arrangement commands.
        controller.ConfigureOutputs( name, count, moveSupported: false, connectedCount: Math.Min( count, 1 ) );
        if ( updateFrame )
        {
            _canvas.RequestFrame( );
        }
    }

    internal static bool IsSelectedDisplayChanged( PreviewDisplay? current, PreviewDisplay? selected ) => current is { } previous &&
        (selected is null || !previous.HasSameGeometry( selected ) ||
         !string.Equals( previous.WindowsIdentity?.TargetId, selected.WindowsIdentity?.TargetId, StringComparison.OrdinalIgnoreCase ));

    private static bool SameOutputPreference( string? previous, string? current ) =>
        WindowsDisplayPreference.TryParse( previous, out var a ) && WindowsDisplayPreference.TryParse( current, out var b )
            ? string.Equals( a.TargetId, b.TargetId, StringComparison.OrdinalIgnoreCase )
            : string.Equals( previous, current, StringComparison.OrdinalIgnoreCase );

    private static PreviewDisplay? FindPreferredOutput( IReadOnlyList<PreviewDisplay> displays, string name )
    {
        var stable = WindowsDisplayPreference.TryParse( name, out var preference );
        PreviewDisplay? preferred = null;
        foreach ( var display in displays )
        {
            if ( stable ? MatchesDisplayTarget( display, preference ) : string.Equals( name, display.OutputName, StringComparison.OrdinalIgnoreCase ) )
            {
                if ( preferred is not null )
                {
                    return null;
                }

                preferred = display;
            }
        }

        return preferred;
    }

    private static bool MatchesDisplayTarget( PreviewDisplay display, WindowsDisplayPreference preference ) =>
        display.WindowsIdentity is { Status: WindowsDisplayIdentityStatus.Identified, TargetId: { } id } &&
        string.Equals( preference.TargetId, id, StringComparison.OrdinalIgnoreCase );

    private static PreviewDisplay? DefaultDisplay( IReadOnlyList<PreviewDisplay> displays ) =>
        displays.FirstOrDefault( display => display.IsBuiltIn ) ?? displays.FirstOrDefault( display => display.IsPrimary ) ?? displays.FirstOrDefault( );
}
