using System.Collections.Frozen;
using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Canvas;

internal sealed class RotateSession : SceneGesture<IRotateContext>
{
    private readonly FrozenSet<ShapeId> _targets;

    private readonly FrozenSet<ShapeId> _turning;

    private readonly System.Collections.Immutable.ImmutableArray<AttachedArrow> _arrows;

    private readonly FrozenDictionary<ShapeId, Rect2> _bounds;

    private readonly SelectionFrame? _movingFrame;

    private readonly Rect2? _fixedBounds;

    private readonly Point2 _pivot;

    private readonly float _start;

    private readonly float _initialAngle;

    private Point2 _screen;

    private float _delta;

    private bool _moved;

    private readonly Point2 _press;

    private readonly float _holdPixels;

    /// <summary>The last preview shown, and the turn it was made from, without the attached arrows.</summary>
    private RotateVisual? _captured;

    private RotateVisual? _capturedFrame;

    /// <param name="holdPixels">How far on screen the pointer travels before a second click's press turns anything: its click radius.</param>
    internal RotateSession( IRotateContext app, Point2 screen, float holdPixels ) : base( app )
    {
        _screen = screen;
        _press = screen;
        _holdPixels = holdPixels;
        var ids = app
            .Index.ExpandGroups( app.Selection )
            .ToHashSet( );

        var selected = Before
            .Shapes.Where( shape => ids.Contains( shape.Id ) )
            .ToArray( );

        var frame = SelectionFrame.For( selected, app.Kinds, app.ShapeContext )!;
        _pivot = frame.Center;
        _initialAngle = frame.Angle;
        var blocked = Before
            .Shapes.Where( shape => shape is { Locked: true, Group: not null } )
            .Select( shape => shape.Group )
            .ToHashSet( );

        _targets = selected
            .Where( shape => !shape.Locked && !blocked.Contains( shape.Group ) )
            .Select( shape => shape.Id )
            .ToFrozenSet( );

        _arrows = Connectors.ArrowsOn( Before, _targets, _targets );

        _movingFrame = SelectionFrame.For( selected
            .Where( shape => _targets.Contains( shape.Id ) )
            .ToArray( ), app.Kinds, app.ShapeContext );

        _fixedBounds = app.Kinds.SelectionBounds( selected.Where( shape => !_targets.Contains( shape.Id ) ), app.ShapeContext );
        _turning = selected
            .Where( shape => app
                .Kinds.For( shape )
                .Capabilities.HasFlag( ShapeCapabilities.Rotate ) )
            .Select( shape => shape.Id )
            .ToFrozenSet( );

        _bounds = selected.ToFrozenDictionary( shape => shape.Id, shape => app
            .Kinds.For( shape )
            .LocalBounds( shape, app.ShapeContext ) );

        var point = app.Viewport.ToScene( screen );
        _start = MathF.Atan2( point.Y - _pivot.Y, point.X - _pivot.X );
    }

    public override string Label => "Rotate";

    private RotateVisual Visual( )
    {
        Rect2? union = null;
        if ( _fixedBounds is { } fixedBox && _movingFrame is { } moving )
        {
            union = moving
                .ToWorld.Then( Affine2.Rotation( _delta, _pivot ) )
                .Transform( moving.Bounds )
                .Union( fixedBox );
        }

        return new( _targets, _bounds, _turning, _pivot, _delta ) { SelectionBounds = union };
    }

    public override Outcome Update( InputEvent input )
    {
        if ( Position( input ) is not { } screen || !_moved && (screen - _press).Length < _holdPixels )
        {
            return Outcome.Consumed;
        }

        if ( _targets.Count == 0 )
        {
            return Outcome.Consumed;
        }

        _screen = screen;
        var point = State.Viewport.ToScene( screen );
        var angle = MathF.Atan2( point.Y - _pivot.Y, point.X - _pivot.X ) - _start;
        var shift = input is PointerMoved { Mods: var motionMods }
            ? motionMods.HasFlag( Modifiers.Shift )
            : input is PointerButton { Mods: var buttonMods } && buttonMods.HasFlag( Modifiers.Shift );

        if ( shift )
        {
            angle = MathF.Round( (_initialAngle + angle) / (MathF.PI / 12) ) * (MathF.PI / 12) - _initialAngle;
        }

        _delta = ShapeTransforms.NormalizeAngle( angle );
        if ( !_moved && MathF.Abs( _delta ) > 0.001f )
        {
            _moved = true;
            State.TakePreview( this, new( Before, shape => Visual( )
                .Resolve( shape ), visual: FollowedVisual ) );
        }

        return Outcome.Consumed;
    }

    /// <summary>
    /// The preview of the turn so far. A frame built while the pointer rests shows the one before, attached arrows and all, so the frame finds
    /// the document unchanged.
    /// </summary>
    private RotateVisual FollowedVisual( )
    {
        var visual = Visual( );
        if ( _captured is { } last && visual == _capturedFrame )
        {
            return last;
        }

        _capturedFrame = visual;
        _captured = visual with { Followers = Connectors.Following( _arrows, visual.Resolve, State.Kinds, State.ShapeContext ) };

        return _captured;
    }

    public override EditResult<Scene>? Commit( ) => !_moved || MathF.Abs( _delta ) <= 0.001f
        ? null
        : SceneEdits.Transform( Before, _targets, Visual( )
            .Resolve );

    public override void Build( DisplayListBuilder builder, LayoutContext layout )
    {
        if ( !_moved )
        {
            return;
        }

        var point = new Point2( Math.Clamp( _screen.X + 12, 8, MathF.Max( 8, layout.Viewport.Width - 76 ) ),
            Math.Clamp( _screen.Y - 16, 8, MathF.Max( 8, layout.Viewport.Height - 36 ) ) );

        var degrees = ShapeTransforms.NormalizeAngle( _initialAngle + _delta ) * 180 / MathF.PI;
        builder.Add( new( new( NodeLayer.Live, LocalNames.RotationAngle, 0 ), new( point.X, point.Y, point.X + 68, point.Y + 28 ), NodeSpace.Screen,
            new WidgetVisual( LocalNames.Angle, MathF.Round( degrees ) + "°" ) ) );
    }
}

file static class LocalNames
{
    internal const string Angle = "angle";

    internal const string RotationAngle = "rotation-angle";
}
