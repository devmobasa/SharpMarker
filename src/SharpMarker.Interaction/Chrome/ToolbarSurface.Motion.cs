using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Chrome;

internal sealed partial class ToolbarSurface
{
    private const double LayoutMotionMs = 150;

    private const string LeavingSuffix = ":leaving";

    private readonly DisplayListBuilder _motionBuilder = new( );

    private ImmutableArray<DisplayNode> _layoutBefore = [];

    private FrameSchedule? _layoutMotion;

    private Point2 _layoutAnchor;

    private readonly Dictionary<NodeKey, DisplayNode> _oldLayoutNodes = [];

    private readonly HashSet<NodeKey> _newLayoutKeys = [];

    public override bool IsTransitioning => !App.MotionReduced && _layoutMotion is { } motion && motion.Elapsed( App.Clock.Timestamp ) < LayoutMotionMs;

    public override void SettleMotion( )
    {
        _layoutMotion = null;
        _layoutBefore = [];
        _oldLayoutNodes.Clear( );
    }

    /// <summary>
    /// While the layout slides, its controls are drawn between their old and new places but presses meet the new ones, so a press settles
    /// the slide and does nothing else: a tool drawn under the pointer is never mistaken for the grip. The next press meets the controls
    /// where they are drawn.
    /// </summary>
    private bool TrySettleLayoutMotion( InputEvent input )
    {
        if ( input is not PointerButton { Pressed: true } || !IsTransitioning )
        {
            return false;
        }

        SettleMotion( );

        return true;
    }

    private void BeginLayoutMotion( ToolbarConfig toolbar )
    {
        if ( _lastConfig is null || _lastConfig.Layout == toolbar.Layout || App.MotionReduced || Bounds.IsEmpty )
        {
            return;
        }

        _motionBuilder.Clear( );
        base.Build( _motionBuilder, new( LayoutSize ) );
        _layoutBefore = _motionBuilder.Build( );
        _oldLayoutNodes.Clear( );
        foreach ( var node in _layoutBefore )
        {
            _oldLayoutNodes[node.Key] = node;
        }

        var pointer = App.Pointer ?? Bounds.Center;
        _layoutAnchor = new( pointer.X <= Bounds.Center.X ? Bounds.Left : Bounds.Right, Bounds.Center.Y );
        _layoutMotion = new( App.Clock, App.Clock.Timestamp, FrameSchedule.FrameMs );
    }

    private void TickLayoutMotion( long now )
    {
        if ( _layoutMotion is not { } motion || !motion.Reached( now ) )
        {
            return;
        }

        var elapsed = motion.Elapsed( now );
        if ( App.MotionReduced || elapsed >= LayoutMotionMs )
        {
            _layoutMotion = null;
            _layoutBefore = [];
            _oldLayoutNodes.Clear( );

            return;
        }

        motion.WakeAt( FrameSchedule.NextFrame( elapsed, LayoutMotionMs ) );
    }

    private bool BuildLayoutMotion( DisplayListBuilder builder, LayoutContext layout )
    {
        if ( Bounds.IsEmpty || App.ChromeHidesToolbar || App.ChromeShrinksToolbar || !App.Toolbar.Visible || App.Toolbar.Display != ToolbarDisplay.Full )
        {
            _layoutMotion = null;
            _layoutBefore = [];
            _oldLayoutNodes.Clear( );

            return false;
        }

        if ( _layoutMotion is not { } motion || App.MotionReduced || motion.Elapsed( App.Clock.Timestamp ) >= LayoutMotionMs )
        {
            return false;
        }

        _motionBuilder.Clear( );
        base.Build( _motionBuilder, layout );
        var after = _motionBuilder.Build( );
        var progress = ( float ) Math.Clamp( motion.Elapsed( App.Clock.Timestamp ) / LayoutMotionMs, 0, 1 );
        progress = 1 - MathF.Pow( 1 - progress, 3 );
        _newLayoutKeys.Clear( );
        foreach ( var node in after )
        {
            _newLayoutKeys.Add( node.Key );
            if ( _oldLayoutNodes.TryGetValue( node.Key, out var before ) )
            {
                builder.Add( node with { Bounds = InterpolateBounds( before.Bounds, node.Bounds, progress ) } );
            }
            else
            {
                ChromeMotion.Draw( builder, [node], _layoutAnchor, progress, progress );
            }
        }

        foreach ( var node in _layoutBefore )
        {
            if ( !_newLayoutKeys.Contains( node.Key ) )
            {
                var leaving = node with { Key = node.Key with { Owner = node.Key.Owner + LeavingSuffix } };
                ChromeMotion.Draw( builder, [leaving], _layoutAnchor, 1 - progress, 1 - progress );
            }
        }

        return true;
    }

    private static Rect2 InterpolateBounds( Rect2 before, Rect2 after, float amount ) => new(
        before.Left + (after.Left - before.Left) * amount, before.Top + (after.Top - before.Top) * amount,
        before.Right + (after.Right - before.Right) * amount, before.Bottom + (after.Bottom - before.Bottom) * amount );
}
