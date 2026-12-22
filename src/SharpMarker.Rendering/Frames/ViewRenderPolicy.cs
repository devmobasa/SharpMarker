namespace SharpMarker.Rendering;

/// <summary>
/// Measured sharp and transform costs, with headroom to avoid switching for noise, and the view's motion: settled, or in a gesture that chose
/// at its first frame whether its frames are painted sharp or transformed.
/// </summary>
internal sealed class ViewRenderPolicy
{
    /// <summary>
    /// How far, along each side, the kept pixels shrink in a zoom out before a slow gesture folds the ring painted around them into them. Each
    /// time resamples them once more, so they do not follow every frame.
    /// </summary>
    private const float LeastKept = 0.9f;

    /// <summary>The view settled, or in a gesture with the choice it made; one value, moved only by <see cref="Choose"/>.</summary>
    private enum ViewMotion
    {
        Settled,
        SharpGesture,
        TransformedGesture
    }

    private double? _sharp;

    private double? _transform;

    private double _backdrop;

    private long _pixels = 1;

    private double _budget = 8;

    private ViewMotion _motion;

    internal double? SharpEstimate => _sharp;

    internal double BackdropEstimate => _backdrop;

    internal double TransformEstimate => (_transform ?? 0.0000005) * _pixels;

    /// <summary>The choice of the gesture under way; none while the view is settled.</summary>
    internal bool? LatchedChoice => _motion switch
    {
        ViewMotion.SharpGesture => true,
        ViewMotion.TransformedGesture => false,
        _ => null
    };

    /// <summary>
    /// Moves the view's motion on by a frame on an output of these pixels and refresh rate, and answers whether the frame is painted sharp
    /// rather than transformed. A settled frame ends any gesture and is not adaptive. A gesture chooses from the measured costs at its first
    /// frame and keeps the choice until it ends, choosing again only when the output's pixels or refresh change. The last settled estimate
    /// survives the gesture's end and edits; the next full sharp frame updates it.
    /// </summary>
    internal bool Choose( bool transient, long pixels, double refreshHz )
    {
        var budget = Budget( refreshHz );
        var reconfigured = pixels != _pixels || budget != _budget;
        Configure( pixels, budget );
        _motion = Next( transient, reconfigured );

        return _motion == ViewMotion.SharpGesture;
    }

    private ViewMotion Next( bool transient, bool reconfigured )
    {
        if ( !transient )
        {
            return ViewMotion.Settled;
        }

        if ( _motion == ViewMotion.Settled || reconfigured )
        {
            return PrefersSharp( ) ? ViewMotion.SharpGesture : ViewMotion.TransformedGesture;
        }

        return _motion;
    }

    // Seed from 0.5 ns per output pixel, close to the physical nearest-transform cost.
    // A measured cost per pixel replaces the seed; a slow repaint can never seed it.
    private bool PrefersSharp( ) =>
        _sharp is { } sharp && sharp + _backdrop <= _budget && sharp + _backdrop < (_transform ?? 0.0000005) * _pixels * 0.85;

    /// <summary>
    /// Whether a transformed frame first makes the view it shows the kept one, when that shrinks the kept pixels by <paramref name="ratio"/>. In a
    /// zoom out each frame paints the document in all that the kept pixels leave uncovered; once that takes longer than a frame may, later
    /// frames then paint only what is new.
    /// </summary>
    internal bool PrefersRebase( float ratio ) => ratio < LeastKept && TransformEstimate > _budget;

    /// <summary>The time a sharp paint may take at this refresh rate: half its period, and at most 8 ms.</summary>
    private static double Budget( double refreshHz ) => Math.Min( 8, 500 / (double.IsFinite( refreshHz ) && refreshHz > 0 ? refreshHz : 60) );

    /// <summary>Takes the output's pixels and budget; other pixels drop the sharp estimate, which was measured for the old ones.</summary>
    private void Configure( long pixels, double budget )
    {
        if ( pixels != _pixels )
        {
            _sharp = null;
        }

        _pixels = pixels;
        _budget = budget;
    }

    /// <summary>
    /// Takes a full sharp frame's cost. A warm frame, one that laid pressure strokes down from images it keeps, costs less than a frame under
    /// another view, which a sharp gesture paints and which rasterizes them again, so it leaves the estimate as it was.
    /// </summary>
    internal void Sharp( double milliseconds, double backdrop = 0, bool warm = false )
    {
        if ( warm )
        {
            return;
        }

        _sharp = Math.Max( 0, milliseconds - backdrop );
        _backdrop = backdrop;
    }

    internal void Transform( double milliseconds ) => _transform = Average( _transform, milliseconds / _pixels );

    private static double Average( double? average, double sample ) => average is { } previous ? previous * 0.75 + sample * 0.25 : sample;
}
