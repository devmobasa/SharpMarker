using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;

namespace SharpMarker.Interaction.Chrome;

/// <summary>Render-only chrome after its interactive surface has already closed.</summary>
internal sealed class ChromeSnapshotSurface( DocumentReadContext app, ImmutableArray<DisplayNode> picture, Point2 anchor ) : ISurface
{
    internal static readonly SurfaceId SurfaceId = new( SnapshotOwner );

    private const string SnapshotOwner = "chrome-closing";

    internal const double DurationMs = 150;

    private readonly FrameSchedule _frames = new( app.Clock, app.Clock.Timestamp, FrameSchedule.FrameMs );

    private bool _settled;

    public bool IsTransitioning => !_settled && !app.MotionReduced && _frames.Elapsed( app.Clock.Timestamp ) < DurationMs;

    public void SettleMotion( )
    {
        _settled = true;
        _frames.WakeAt( null );
    }

    public SurfaceId Id => SurfaceId;

    public SurfaceTraits Traits => SurfaceTraits.HitTransparent | SurfaceTraits.Context;

    public int StackOrder => 30;

    public bool WantsKeys => false;

    public bool Contains( Point2 point ) => false;

    public Claim ClaimPointer( Point2 point, MouseButton? button ) => Claim.None;

    public Outcome Handle( InputEvent input )
    {
        if ( input is Tick tick && _frames.Reached( tick.Timestamp ) )
        {
            var elapsed = _frames.Elapsed( tick.Timestamp );
            _frames.WakeAt( elapsed >= DurationMs || app.MotionReduced ? null : FrameSchedule.NextFrame( elapsed, DurationMs ) );
        }

        return Outcome.Ignored;
    }

    public void Build( DisplayListBuilder builder, LayoutContext layout )
    {
        var elapsed = _frames.Elapsed( app.Clock.Timestamp );
        if ( _settled || elapsed >= DurationMs || app.MotionReduced )
        {
            return;
        }

        var amount = 1 - ( float ) (elapsed / DurationMs);
        ChromeMotion.Draw( builder, picture, anchor, amount, amount );
    }

    public long? NextDeadline( long now ) => app.MotionReduced ? null : _frames.Due;
}

internal static class ChromeMotion
{
    internal const float MinimumScale = 0.01f;

    internal static void Draw( DisplayListBuilder builder, ImmutableArray<DisplayNode> nodes, Point2 anchor, float amount, float opacity )
    {
        var offset = builder.Offset;
        var scale = builder.CoordinateScale;
        builder.Offset = offset + new Vector2( anchor.X * (1 - amount), anchor.Y * (1 - amount) );
        builder.CoordinateScale = scale * Math.Max( MinimumScale, amount );
        foreach ( var node in nodes )
        {
            builder.Add( opacity == 1 ? node : node with { Opacity = node.Opacity * opacity } );
        }

        builder.Offset = offset;
        builder.CoordinateScale = scale;
    }
}
