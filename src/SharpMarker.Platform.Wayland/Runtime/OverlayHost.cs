using FractionalScale;
using global::PresentationTime;
using global::Wayland;
using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Rendering;
using SkiaSharp;
using Viewporter;

namespace SharpMarker.Platform.Wayland;

/// <summary>
/// One output's share of the overlay: its surface, with its frame pacing and frame callback, buffer chain, composer, scale objects and
/// presentation feedback, and what it last committed. The runtime paints and submits through a host on the owner thread. Single mode has
/// exactly one; a showing across several monitors has one per monitor taking part, all over the one controller.
/// </summary>
internal sealed class OverlayHost( OverlaySurface surface, FrameComposer composer ) : IMonitorHost
{
    internal const uint ScaleUnitsPerInteger = 120;

    Point2 IMonitorHost.Origin => MonitorSpan.OriginOf( this );

    Size2 IMonitorHost.Size => new( Surface.Size.Width, Surface.Size.Height );

    uint? IMonitorHost.OutputId => Surface.CaptureHost?.GlobalId;

    bool IMonitorHost.Mapped => Mapped;

    /// <summary>The surface; Single mode replaces it when the overlay moves to another output.</summary>
    internal OverlaySurface Surface { get; set; } = surface;

    /// <summary>The host's own composer, with its own damage, retained rasters and buffer targets.</summary>
    internal FrameComposer Composer { get; } = composer;

    internal BufferChain? Buffers { get; set; }

    /// <summary>Chains replaced while the compositor may still read them, kept until every buffer is released.</summary>
    internal List<BufferChain> Retired { get; } = [];

    internal WpFractionalScaleV1? Fractional { get; set; }

    /// <summary>The viewporter object that sets the surface's logical size over a fractional-scale buffer.</summary>
    internal WpViewport? ScaleViewport { get; set; }

    /// <summary>The compositor's preferred scale in 120ths, as fractional-scale reports it.</summary>
    internal uint FractionalUnits { get; set; } = ScaleUnitsPerInteger;

    /// <summary>The size and scale the current chain was made for.</summary>
    internal (int Width, int Height, uint Units) Raster { get; set; }

    /// <summary>A size whose chain could not be made, so painting does not retry it every frame.</summary>
    internal (int Width, int Height, uint Units)? FailedRaster { get; set; }

    /// <summary>Something changed that this host has not painted yet.</summary>
    internal bool Dirty { get; set; } = true;

    /// <summary>What the host's surface shows, as a capture sees it; <see cref="Take"/> is its only writer.</summary>
    internal HostFrame Frame { get; private set; }

    /// <summary>The host has committed a buffer, and its surface has not dropped it since.</summary>
    internal bool Mapped => Frame != HostFrame.Unmapped;

    /// <summary>The last commit was a transparent capture frame, so the next one that shows the overlay restores it whole.</summary>
    internal bool RestoreCaptureFrame => Frame is HostFrame.HiddenCommitted or HostFrame.HiddenShown;

    /// <summary>The host shows nothing a capture could see: no frame at all, or its transparent frame was drawn.</summary>
    internal bool HiddenForCapture => Frame is HostFrame.Unmapped or HostFrame.HiddenShown;

    /// <summary>
    /// The host has its transparent frame for a capture: drawn, or committed with its callback still to come. One whose callback was let
    /// go of, when a capture ended before it came, does not count, so it is committed again rather than waiting for a callback that will
    /// not come.
    /// </summary>
    internal bool HoldsTransparentFrame => Frame switch
    {
        HostFrame.HiddenShown => true,
        HostFrame.HiddenCommitted => Surface.Frames.HasCallback,
        _ => false
    };

    /// <summary>Every buffer was busy at the last paint; a release paints again.</summary>
    internal bool WaitingBuffer { get; set; }

    /// <summary>The last frame shown that was not a capture frame, in the chain that holds it, at its raster scale.</summary>
    internal (BufferChain? Chain, SKBitmap Bitmap, float Scale)? Shown { get; set; }

    /// <summary>The last frame committed, capture frames included, so tests can check what every commit held.</summary>
    internal SKBitmap? Committed { get; set; }

    /// <summary>
    /// This monitor passes input to the desktop: its passthrough, kept when the toolbar left it and taken back when the toolbar returns. A
    /// monitor without the toolbar then takes no input at all.
    /// </summary>
    internal bool PassesThrough { get; set; }

    /// <summary>Presentation feedback still outstanding; the compositor destroys each with its event, the client cannot.</summary>
    internal List<WpPresentationFeedback> Feedbacks { get; } = [];

    /// <summary>When a paced render that waited for its callback paints, learnt from this monitor's refresh.</summary>
    internal RenderDeadline Deadline { get; } = new( );

    /// <summary>
    /// The frame <paramref name="change"/> leads to. A commit replaces whatever the surface showed and an unmap leaves nothing; the drawn
    /// callback counts only for the transparent frame it belongs to, so a late one changes nothing.
    /// </summary>
    internal static HostFrame After( HostFrame frame, HostFrameEvent change ) => change switch
    {
        HostFrameEvent.CommittedNormal => HostFrame.Normal,
        HostFrameEvent.CommittedTransparent => HostFrame.HiddenCommitted,
        HostFrameEvent.TransparentDrawn when frame == HostFrame.HiddenCommitted => HostFrame.HiddenShown,
        HostFrameEvent.Unmapped => HostFrame.Unmapped,
        _ => frame
    };

    /// <summary>The frame's one writer: takes the frame <paramref name="change"/> leads to.</summary>
    internal void Take( HostFrameEvent change ) => Frame = After( Frame, change );

    /// <summary>The raster scale in 120ths: fractional-scale's preference, or the surface's integer scale.</summary>
    internal uint Units( bool fractional ) => fractional ? FractionalUnits : checked(( uint ) Surface.Scale * ScaleUnitsPerInteger);

    /// <summary>Replaces native resources, preserving this host's model and geometry; the caller retargets input before disposing the old surface.</summary>
    internal OverlaySurface ReplaceSurface( OverlaySurface replacement, WaylandConnection connection, bool fractional, Action requestFrame )
    {
        var previous = Surface;
        previous.Frames.Abandon( );
        DestroyFeedbacks( );
        Deadline.Forget( );
        DestroyScaleObjects( );
        Surface = replacement;
        if ( !ReferenceEquals( previous.CaptureHost, replacement.CaptureHost ) )
        {
            FractionalUnits = checked(( uint ) replacement.Scale * ScaleUnitsPerInteger);
        }

        if ( fractional )
        {
            Fractional = connection.FractionalScales!.GetFractionalScale( replacement.Surface );
            Fractional.Events = new FractionalScaleEvents( this, requestFrame );
            ScaleViewport = connection.Viewporter!.GetViewport( replacement.Surface );
        }

        RetireBuffers( );
        Shown = null;
        Committed = null;
        FailedRaster = null;
        WaitingBuffer = false;
        Take( HostFrameEvent.Unmapped );

        return previous;
    }

    /// <summary>Moves the current chain to the retired ones, which stay until the compositor releases their buffers.</summary>
    internal void RetireBuffers( )
    {
        if ( Buffers is null )
        {
            return;
        }

        Buffers.Retire( );
        Retired.Add( Buffers );
        Buffers = null;
    }

    internal void DestroyFeedbacks( )
    {
        foreach ( var feedback in Feedbacks )
        {
            feedback.DestroyProxy( );
        }

        Feedbacks.Clear( );
    }

    /// <summary>Destroys the scale objects bound to the surface, before the surface itself goes.</summary>
    internal void DestroyScaleObjects( )
    {
        Fractional?.Destroy( );
        ScaleViewport?.Destroy( );
        Fractional = null;
        ScaleViewport = null;
    }

    /// <summary>Every chain this host still holds, retired ones first.</summary>
    internal IEnumerable<BufferChain> Chains( ) => Buffers is null ? Retired : Retired.Append( Buffers );
}
