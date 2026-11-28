using SharpMarker.Domain;

namespace SharpMarker.Platform.Wayland;

/// <summary>
/// A monitor without the toolbar keeps the passthrough it was left with, and takes no input meanwhile; the toolbar arriving there takes
/// it back.
/// </summary>
internal sealed partial class MonitorSpan
{
    /// <summary>An empty input region: a monitor that keeps passthrough takes no clicks while the toolbar is elsewhere.</summary>
    private static readonly Rect2 NoInput = new( 0, 0, 0, 0 );

    /// <summary>A monitor other than the toolbar's keeps passthrough, and takes no input until the toolbar comes back.</summary>
    internal bool PassesThroughElsewhere
    {
        get
        {
            var mirrors = Mirrors;
            for ( var index = 0; index < mirrors.Count; index++ )
            {
                if ( mirrors[index].PassesThrough )
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>Every monitor other than the toolbar's takes drawing again; its input region widens with its next frame.</summary>
    internal void EndPassthroughElsewhere( )
    {
        var mirrors = Mirrors;
        for ( var index = 0; index < mirrors.Count; index++ )
        {
            mirrors[index].PassesThrough = false;
        }

        owner.RequestFrame( );
    }

    /// <summary>A monitor without the toolbar takes all input, for drawing, or none while it keeps passthrough.</summary>
    internal static Rect2? MirrorInput( OverlayHost host ) => host.PassesThrough ? NoInput : null;

    /// <summary>
    /// A monitor that kept passthrough and now shows a board, where nothing beneath could take the input, takes drawing again, as the
    /// toolbar's monitor leaves passthrough then.
    /// </summary>
    internal void SettleMirrorPassthrough( OverlayHost host )
    {
        if ( host.PassesThrough && !controller.ShowsLiveDesktop( _policy.OwnPageOf( host ) ) )
        {
            host.PassesThrough = false;
        }
    }
}
