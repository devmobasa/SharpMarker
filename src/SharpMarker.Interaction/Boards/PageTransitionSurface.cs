using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;

namespace SharpMarker.Interaction.Boards;

/// <summary>A render-only snapshot after a committed page switch. Input and exports already use the new document.</summary>
public sealed record PageTransitionVisual( Scene Previous, Backdrop Before, Viewport PreviousView, Scene Next, Backdrop After, Viewport NextView,
    float Progress, int Direction, bool FadeOnly )
{
    public Rect2? Card { get; init; }
}

internal sealed class PageTransitionSurface( DocumentReadContext app, PageTransitionVisual snapshot ) : ISurface
{
    internal static readonly SurfaceId SurfaceId = new( TransitionOwner );

    private const string TransitionOwner = "page-transition";

    private const double SlideMs = 144;

    private const double FadeMs = 120;

    private readonly FrameSchedule _frames = new( app.Clock, app.Clock.Timestamp, FrameSchedule.FrameMs );

    private bool _settled;

    /// <summary>When the surface was last built, until a frame that has it is shown.</summary>
    private long? _built;

    private bool _shown;

    public bool IsTransitioning => !IsFinished( app.Clock.Timestamp );

    public void SettleMotion( )
    {
        _settled = true;
        _frames.WakeAt( null );
    }

    /// <summary>
    /// The motion begins once its first frame is on screen: that one paints the page opened, and the time it takes would otherwise be missing
    /// from the start of the motion.
    /// </summary>
    public void FrameShown( )
    {
        if ( _shown || _built is not { } built )
        {
            return;
        }

        _shown = true;
        _frames.StartLater( app.Clock.Timestamp - built );
    }

    private readonly Rect2 _damage = TransitionBounds( app, snapshot );

    private const float StrokeJoinReach = 4;

    private const float PaintPadding = 16;

    private static Rect2 TransitionBounds( DocumentReadContext context, PageTransitionVisual visual )
    {
        var full = new Rect2( 0, 0, visual.NextView.Size.Width, visual.NextView.Size.Height );
        if ( !visual.Before.IsLive || !visual.After.IsLive )
        {
            return full;
        }

        Rect2? bounds = null;
        bounds = DrawingBounds( context, visual.Previous, visual.PreviousView, bounds );
        bounds = DrawingBounds( context, visual.Next, visual.NextView, bounds );

        return bounds ?? default;
    }

    private static Rect2? DrawingBounds( DocumentReadContext context, Scene scene, Viewport view, Rect2? bounds )
    {
        foreach ( var shape in scene.Shapes )
        {
            var world = context.Kinds.WorldBounds( shape, context.ShapeContext ).Inflate( shape.Style.Width * StrokeJoinReach + PaintPadding );
            var screen = view.ToScreen( world );
            bounds = bounds is { } existing ? existing.Union( screen ) : screen;
        }

        return bounds;
    }

    public SurfaceId Id => SurfaceId;

    public SurfaceTraits Traits => SurfaceTraits.HitTransparent;

    public int StackOrder => 1;

    public bool WantsKeys => false;

    private double Duration => snapshot.FadeOnly || snapshot.Previous.Board != snapshot.Next.Board ? FadeMs : SlideMs;

    private bool IsFinished( long now ) => _settled || app.MotionReduced || _frames.Elapsed( now ) >= Duration || app.Scene.Id != snapshot.Next.Id;

    public bool Contains( Point2 point ) => false;

    public Claim ClaimPointer( Point2 point, MouseButton? button ) => Claim.None;

    public Outcome Handle( InputEvent input )
    {
        if ( input is Tick tick && _frames.Reached( tick.Timestamp ) )
        {
            var elapsed = _frames.Elapsed( tick.Timestamp );
            _frames.WakeAt( IsFinished( tick.Timestamp ) ? null : FrameSchedule.NextFrame( elapsed, Duration ) );
        }

        return Outcome.Ignored;
    }

    public void Build( DisplayListBuilder builder, LayoutContext layout )
    {
        var now = app.Clock.Timestamp;
        if ( IsFinished( now ) )
        {
            return;
        }

        _built = now;
        var progress = ( float ) Math.Clamp( _frames.Elapsed( now ) / Duration, 0, 1 );
        progress = 1 - MathF.Pow( 1 - progress, 3 );
        builder.Add( new( new( NodeLayer.Presentation, TransitionOwner, 0 ), _damage,
            NodeSpace.Screen, snapshot with { Progress = progress } ) );
    }

    public long? NextDeadline( long now ) => IsFinished( now ) ? null : _frames.Due;
}
