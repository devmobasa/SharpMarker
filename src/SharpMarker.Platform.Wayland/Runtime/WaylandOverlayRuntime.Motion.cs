namespace SharpMarker.Platform.Wayland;

public sealed partial class WaylandOverlayRuntime
{
    private bool _renderedTransition;

    private bool _shownTransition;

    private Action? _afterShownFrame;

    /// <summary>The last submitted visible buffer contains an intermediate page or chrome snapshot.</summary>
    public bool ShowsVisualTransition => _shownTransition;

    /// <summary>An action waits for the next clean frame shown, so that frame is committed whole.</summary>
    private bool AwaitsShownFrame => _afterShownFrame is not null;

    /// <summary>Sampling waits for the compositor to acknowledge a clean frame, including when ordinary frame callbacks are disabled.</summary>
    public void AfterNextShownFrame( Action ready )
    {
        ArgumentNullException.ThrowIfNull( ready );

        _afterShownFrame = ready;
        RequestFrame( );
    }

    private Action? TakeShownFrameAction( bool captureFrame )
    {
        if ( captureFrame || _renderedTransition )
        {
            return null;
        }

        var ready = _afterShownFrame;
        _afterShownFrame = null;

        return ready;
    }
}
