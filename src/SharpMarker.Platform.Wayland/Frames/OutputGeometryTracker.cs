using global::Wayland;

namespace SharpMarker.Platform.Wayland;

/// <summary>
/// Accumulates one output's <c>wl_output</c> and xdg-output v3 events and publishes them together
/// at <c>wl_output.done</c>. Readers only see committed snapshots, never half-applied changes.
/// Owned by the Wayland dispatch thread that delivers the output's events.
/// </summary>
internal sealed class OutputGeometryTracker( int wlOutputVersion )
{
    /// <summary><c>wl_output</c> version that introduced the <c>name</c> event.</summary>
    private const int NamedOutputVersion = 4;

    private PixelSize? _mode;

    private int _refreshMilliHz = 60_000;

    private OutputTransform? _transform = OutputTransform.Normal;

    private string? _outputName;

    private string? _xdgName;

    private (int X, int Y)? _logicalPosition;

    private PixelSize? _logicalSize;

    /// <summary>Counts <c>wl_output.done</c> commits, so a capture can tell whether the output changed since it was asked for.</summary>
    public long Generation { get; private set; }

    /// <summary>Latest geometry published by <c>wl_output.done</c>; absent before the first one.</summary>
    public OutputGeometry? Committed { get; private set; }

    public void SetCurrentMode( int width, int height, int refreshMilliHz = 60_000 )
    {
        _mode = new PixelSize( width, height );
        _refreshMilliHz = refreshMilliHz > 0 ? refreshMilliHz : 60_000;
    }

    public void SetTransform( WlOutput.TransformEnum transform ) => _transform = MapTransform( transform );

    public void SetOutputName( string name ) => _outputName = name;

    public void SetXdgName( string name ) => _xdgName = name;

    public void SetLogicalPosition( int x, int y ) => _logicalPosition = (x, y);

    public void SetLogicalSize( int width, int height ) => _logicalSize = new PixelSize( width, height );

    /// <summary>Handles <c>wl_output.done</c>, the atomic commit point for both protocols on xdg-output v3.</summary>
    public void Commit( )
    {
        LogicalRect? logical = _logicalPosition is { } position && _logicalSize is { } size
            ? new LogicalRect( position.X, position.Y, size.Width, size.Height )
            : null;

        Committed = new OutputGeometry( ResolveName( ), _mode, _transform, logical, _refreshMilliHz );
        Generation++;
    }

    /// <summary>
    /// <c>wl_output.name</c> is authoritative from v4. An xdg-output name is only a fallback for
    /// older outputs and never overrides the v4 name, even when that name has not been sent.
    /// </summary>
    private string? ResolveName( ) => wlOutputVersion >= NamedOutputVersion ? _outputName : _outputName ?? _xdgName;

    /// <summary>Maps a protocol transform; an unknown value leaves the orientation, and so native size, unknown.</summary>
    internal static OutputTransform? MapTransform( WlOutput.TransformEnum transform ) => transform switch
    {
        WlOutput.TransformEnum.Normal => OutputTransform.Normal,
        WlOutput.TransformEnum.D90 => OutputTransform.Rotated90,
        WlOutput.TransformEnum.D180 => OutputTransform.Rotated180,
        WlOutput.TransformEnum.D270 => OutputTransform.Rotated270,
        WlOutput.TransformEnum.Flipped => OutputTransform.Flipped,
        WlOutput.TransformEnum.Flipped90 => OutputTransform.Flipped90,
        WlOutput.TransformEnum.Flipped180 => OutputTransform.Flipped180,
        WlOutput.TransformEnum.Flipped270 => OutputTransform.Flipped270,
        _ => null,
    };
}
