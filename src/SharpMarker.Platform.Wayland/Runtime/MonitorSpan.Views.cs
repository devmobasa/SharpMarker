using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Platform.Wayland;

/// <summary>The other monitors taking part, as a capture across monitors reads them and draws the overlay's drawing over each.</summary>
internal sealed partial class MonitorSpan
{
    private const int MaximumOutputLabelCharacters = 32;

    private WaylandConnection.OutputHost? _labelledOutput;

    private string? _labelledName;

    private string? _outputLabel;

    private string? _labelledLanguage;

    /// <summary>Runs on every loop pass, so the label is rebuilt only when the output, its committed name, or the language changes.</summary>
    internal void RefreshOutputs( bool canChooseOutput )
    {
        // A shared canvas counts only the monitors taking part: Next and Previous monitor never take it to a monitor without a role.
        var connected = connection.Outputs.Count( );
        var count = AcrossShowing ? MonitorCount : connected;
        var output = Toolbar.Surface.CaptureHost;
        var name = output?.Committed?.Name;
        if ( !ReferenceEquals( output, _labelledOutput ) || name != _labelledName || _labelledLanguage != controller.UiText.Language )
        {
            _labelledOutput = output;
            _labelledName = name;
            _labelledLanguage = controller.UiText.Language;
            _outputLabel = OutputLabel( output, name );
        }

        var label = _outputLabel;
        if ( controller.State.ActiveOutputName != label || controller.State.OutputCount != count )
        {
            owner.RequestFrame( );
        }

        controller.ConfigureOutputs( label, count, canChooseOutput, MonitorCount, connected );
        JoinNewMonitors( );
        FollowLayout( );
        Policy.KeepActivePage( );
    }

    private string? OutputLabel( WaylandConnection.OutputHost? output, string? name )
    {
        var label = output is not null && string.IsNullOrWhiteSpace( name ) ? controller.OutputDisplayName( output.GlobalId ) : name;

        return label is { Length: > MaximumOutputLabelCharacters } ? label[..(MaximumOutputLabelCharacters - 1)] + "…" : label;
    }

    internal string? OutputUnderPointer( Point2? desktopPointer )
    {
        if ( desktopPointer is not { } point )
        {
            return PointedOutput;
        }

        string? selected = null;
        foreach ( var output in connection.Outputs )
        {
            if ( output.Committed is { Name: { } name, Logical: { } logical } && logical.Contains( point ) )
            {
                if ( selected is not null )
                {
                    return null;
                }

                selected = name;
            }
        }

        return selected;
    }

    /// <summary>
    /// The other monitors taking part, by output name: a freeze of every monitor reads each of them too, while the overlay is hidden on all of
    /// them, one showing a board among them, so the freeze has that monitor's own desktop wherever the toolbar goes.
    /// </summary>
    internal IReadOnlyList<string> MonitorsElsewhere => [.. Mirrors
        .Select( host => host.Surface.CaptureHost?.Committed?.Name )
        .OfType<string>( )];

    /// <summary>The other monitors taking part, as a picture of all monitors reads them: each output's geometry as it was committed.</summary>
    internal ImmutableArray<CaptureGeometry> OtherMonitorGeometries =>
    [
        .. Mirrors
            .Select( host => host.Surface.CaptureOutput )
            .OfType<OutputGeometry>( )
            .Select( OutputGeometry.Capture )
    ];

    /// <summary>The other monitors taking part, with the viewport each shows the canvas in and the page each keeps of its own.</summary>
    internal ImmutableArray<MonitorView> OtherMonitorViews =>
    [
        .. Mirrors
            .Select( MonitorViewOf )
            .OfType<MonitorView>( )
    ];

    /// <summary>
    /// The unzoomed area a page's monitors show, including each output's place and the page's board offset. A page shared by monitors
    /// includes them all. Single mode and pages with no current monitor keep the thumbnail's reference frame.
    /// </summary>
    internal Rect2? ThumbnailFrame( SceneId page )
    {
        if ( !AcrossShowing )
        {
            return null;
        }

        Rect2? frame = null;
        foreach ( var host in Hosts )
        {
            var own = _policy.OwnPageOf( host );
            if ( (own ?? controller.ActivePage) != page )
            {
                continue;
            }

            var viewport = host == Toolbar ? controller.State.Viewport : MirrorViewport( host, own );
            frame = frame?.Union( viewport.DesktopArea ) ?? viewport.DesktopArea;
        }

        return frame;
    }

    /// <summary>
    /// The viewport another monitor shows the canvas in: at 100% and at its own place, at its own page's offset where it keeps one, and over
    /// its own frozen tile while every monitor is frozen and its page, its own or the active one, shows the live desktop.
    /// </summary>
    internal Viewport MirrorViewport( OverlayHost host, SceneId? page )
    {
        var size = new Size2( host.Surface.Size.Width, host.Surface.Size.Height );
        var offset = page is { } own ? controller.PageOffset( own ) : controller.State.Viewport.Offset;
        var frozen = controller.ShowsLiveDesktop( page ) ? FrozenTileOf( host ) : null;

        return new( size ) { Offset = offset, SurfaceOffset = SurfaceOffsetOf( host ), Frozen = frozen };
    }

    private MonitorView? MonitorViewOf( OverlayHost host )
    {
        if ( host.Surface.CaptureOutput?.Name is not { } name )
        {
            return null;
        }

        var page = _policy.OwnPageOf( host );

        return new( name, MirrorViewport( host, page ), page );
    }

    /// <summary>
    /// The monitor's own frozen desktop while every monitor is frozen and it stands where it stood when it was read; one that has moved or
    /// changed size since shows its live desktop rather than pixels that no longer fit it.
    /// </summary>
    private FrozenBackground? FrozenTileOf( OverlayHost host )
    {
        var frozen = controller.State.Viewport.Frozen;
        if ( frozen is not { Tiles.IsEmpty: false } || MonitorPlaceOf( host ) is not { } place )
        {
            return null;
        }

        return frozen.TileFor( place.Output, place.Area );
    }

    /// <summary>Where a monitor stands in the desktop layout under its output's name, as a freeze's tiles record it; none before it is known.</summary>
    private static MonitorPlace? MonitorPlaceOf( OverlayHost host ) =>
        host.Surface.CaptureHost is { Committed: { Logical: not null, Name: { } name } } output ? new( name, Logical( output ) ) : null;
}
