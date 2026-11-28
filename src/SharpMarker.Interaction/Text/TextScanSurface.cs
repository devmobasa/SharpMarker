using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Text;

/// <summary>A tint over the region being read, with a band <paramref name="Band"/> of the way down it.</summary>
public sealed record TextScanVisual( float Band )
{
    /// <summary>The tint alone marks the region, with no band, as reduced motion shows it.</summary>
    public bool Still { get; init; }
}

/// <summary>
/// While Tesseract reads, a band sweeps down the region, as in wayscriber; the result then shows in a chip beside it and fades. A
/// quick result still lets the sweep finish its pass, so the scan never flickers. With reduced motion, as in wayscriber, a still tint marks the
/// region, and the chip shows as soon as the result comes and stays opaque until it goes. It takes no input.
/// </summary>
internal sealed class TextScanSurface( ITextScanContext app, Rect2 region ) : ISurface
{
    internal static readonly SurfaceId SurfaceId = new( LocalNames.TextScan );

    private const double SweepMs = 1200;

    private const double CardMs = 4500;

    private const double FadeMs = 450;

    /// <summary>Frames while the band sweeps and while the chip fades, and one wake between, when the fade begins.</summary>
    private readonly FrameSchedule _frames = new( app.Clock, app.Clock.Timestamp, FrameSchedule.FrameMs );

    private (string Text, double At)? _result;

    /// <summary>A result that snapped stays opaque until it goes, even if motion returns before then.</summary>
    private bool _stillResult;

    public SurfaceId Id => SurfaceId;

    public SurfaceTraits Traits => SurfaceTraits.HitTransparent;

    public int StackOrder => 18;

    public bool WantsKeys => false;

    public bool Contains( Point2 point ) => false;

    public Claim ClaimPointer( Point2 point, MouseButton? button ) => Claim.None;

    public Outcome Handle( InputEvent input )
    {
        if ( input is Tick tick && (app.MotionReduced || _frames.Due is null || _frames.Reached( tick.Timestamp )) )
        {
            _frames.WakeAt( WakeAfter( _frames.Elapsed( tick.Timestamp ) ) );
        }

        return Outcome.Ignored;
    }

    private double Elapsed => _frames.Elapsed( app.Clock.Timestamp );

    /// <summary>The chip appears once the running pass reaches the bottom, or at once with reduced motion.</summary>
    internal void Settle( string text )
    {
        var elapsed = Elapsed;
        _result = (text, app.MotionReduced ? elapsed : Math.Max( 1, Math.Ceiling( elapsed / SweepMs ) ) * SweepMs);
    }

    internal bool Settled => _result is not null;

    /// <summary>How long until the settled result's chip appears; none to wait before it settles or once it shows.</summary>
    internal double ResultDelayMs => _result is { } result ? Math.Max( 0, result.At - Elapsed ) : 0;

    internal bool Expired => _result is { } result && Elapsed >= result.At + CardMs;

    public void Build( DisplayListBuilder builder, LayoutContext layout )
    {
        var elapsed = Elapsed;
        if ( _result is not { } result || elapsed < result.At )
        {
            builder.Add( new( new( NodeLayer.Overlay, LocalNames.TextScan, 0 ), region, NodeSpace.Screen,
                new TextScanVisual( ( float ) (elapsed % SweepMs / SweepMs) ) { Still = app.MotionReduced } ) );

            return;
        }

        var width = Math.Min( layout.Viewport.Width - 8, 12 + result.Text.Length * 7 );
        var left = Math.Clamp( region.Center.X - width / 2, 4, Math.Max( 4, layout.Viewport.Width - width - 4 ) );
        var top = region.Bottom + 6 + 22 > layout.Viewport.Height - 36 ? Math.Max( 4, region.Top - 28 ) : region.Bottom + 6;
        _stillResult |= app.MotionReduced;
        var opacity = _stillResult ? 1 : Math.Clamp( ( float ) ((result.At + CardMs - elapsed) / FadeMs), 0, 1 );
        builder.Add( new( new( NodeLayer.Overlay, LocalNames.TextScan, 0 ), new( left, top, left + width, top + 22 ), NodeSpace.Screen,
            new ChipVisual( result.Text, opacity ) ) );
    }

    /// <summary>
    /// The due wake, or at once when none is due but one should be, so the sweep and the chip pick up again however they stopped: a result
    /// that came while reduced motion had stilled the sweep, or reduced motion turned off mid-scan.
    /// </summary>
    public long? NextDeadline( long now ) => _frames.Due ?? (WakeAfter( Elapsed ) is null ? null : now);

    /// <summary>
    /// The next wake after <paramref name="elapsed"/>: the next frame of the sweep, or once the chip shows, the start of its fade, then
    /// each frame of the fade until it has gone.
    /// </summary>
    private double? WakeAfter( double elapsed )
    {
        if ( _result is not { } result || elapsed < result.At )
        {
            return app.MotionReduced ? _result?.At : FrameSchedule.NextFrame( elapsed, _result?.At ?? double.MaxValue );
        }

        _stillResult |= app.MotionReduced;
        var fade = _stillResult ? result.At + CardMs : result.At + CardMs - FadeMs;
        if ( elapsed < fade )
        {
            return fade;
        }

        return elapsed < result.At + CardMs ? FrameSchedule.NextFrame( elapsed, result.At + CardMs ) : null;
    }
}

file static class LocalNames
{
    internal const string TextScan = "text-scan";
}
