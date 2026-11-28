using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;

namespace SharpMarker.Interaction.Presentation;

/// <summary>
/// The copy flash: an accent outline around what was copied that fades out over 350 ms, after <paramref name="delayMs"/>. It is chrome on a
/// surface of its own, never in the document or its history, and a capture frame, an export or a PDF has no surface to show it. It shows only
/// on the page it was made on. A new copy replaces it, and as a transient surface it goes with a page change, a hide or a move to another
/// output. Reduced motion keeps the outline opaque until it expires, with no frame wakes during the fade. It takes no input.
/// </summary>
internal sealed class CopyFlashSurface( DocumentReadContext app, CopyFlashTarget target, double delayMs ) : ISurface
{
    internal static readonly SurfaceId SurfaceId = new( LocalNames.CopyFlash );

    /// <summary>A wake when the outline appears and as it goes, with fade frames between them unless motion is reduced.</summary>
    private readonly FrameSchedule _frames = new( app.Clock, app.Clock.Timestamp, FirstWakeMs( delayMs, app.MotionReduced ) );

    /// <summary>A flash that snapped stays opaque if motion returns before it expires.</summary>
    private bool _still = app.MotionReduced;

    private double EndMs => delayMs + CopyFlashValues.DurationMs;

    public SurfaceId Id => SurfaceId;

    public SurfaceTraits Traits => SurfaceTraits.HitTransparent;

    /// <summary>Just above the canvas; its node's layer, not this order, puts it under the chrome.</summary>
    public int StackOrder => 1;

    public bool WantsKeys => false;

    public bool Contains( Point2 point ) => false;

    public Claim ClaimPointer( Point2 point, MouseButton? button ) => Claim.None;

    /// <summary>Whether the outline has faded out, so the surface can go.</summary>
    internal bool Expired => _frames.Elapsed( app.Clock.Timestamp ) >= EndMs;

    public Outcome Handle( InputEvent input )
    {
        if ( input is Tick tick && (app.MotionReduced || _frames.Reached( tick.Timestamp )) )
        {
            _still |= app.MotionReduced;
            var elapsed = _frames.Elapsed( tick.Timestamp );
            _frames.WakeAt( WakeAfter( elapsed ) );
        }

        return Outcome.Ignored;
    }

    public void Build( DisplayListBuilder builder, LayoutContext layout )
    {
        if ( Opacity( _frames.Elapsed( app.Clock.Timestamp ) ) is not { } opacity || app.Scene.Id != target.Scene )
        {
            return;
        }

        if ( target.Outline( app.Viewport, layout.Viewport ) is not { } outline )
        {
            return;
        }

        builder.Add( new( new( NodeLayer.Presentation, LocalNames.CopyFlash, 0 ), CopyFlashTarget.Extent( outline ), NodeSpace.Screen,
            new CopyFlashVisual( outline, opacity ) ) );
    }

    /// <summary>
    /// Reduced motion turned on while the flash shows snaps it at the settle after the change: it stays opaque to its end, even if motion
    /// returns, and wakes only as it appears and as it goes.
    /// </summary>
    public void Reflow( )
    {
        if ( _still || !app.MotionReduced )
        {
            return;
        }

        _still = true;
        _frames.WakeAt( _frames.Elapsed( app.Clock.Timestamp ) < delayMs ? delayMs : EndMs );
    }

    public long? NextDeadline( long now ) => _frames.Due;

    /// <summary>The first wake: as the flash appears, or with no delay its first fade frame, or its end while motion is reduced.</summary>
    private static double FirstWakeMs( double delayMs, bool still )
    {
        if ( delayMs > 0 )
        {
            return delayMs;
        }

        return still ? delayMs + CopyFlashValues.DurationMs : FrameSchedule.FrameMs;
    }

    private double? WakeAfter( double elapsed )
    {
        if ( elapsed < delayMs )
        {
            return delayMs;
        }

        if ( elapsed >= EndMs )
        {
            return null;
        }

        return _still ? EndMs : FrameSchedule.NextFrame( elapsed, EndMs );
    }

    /// <summary>Fully shown until expiry with reduced motion, otherwise fading evenly; none before it appears or once it has gone.</summary>
    private float? Opacity( double elapsed )
    {
        if ( elapsed < delayMs || elapsed >= EndMs )
        {
            return null;
        }

        return _still ? 1 : 1 - ( float ) ((elapsed - delayMs) / CopyFlashValues.DurationMs);
    }
}

file static class LocalNames
{
    internal const string CopyFlash = "copy-flash";
}
