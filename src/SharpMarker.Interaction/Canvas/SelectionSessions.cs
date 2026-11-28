using System.Collections.Frozen;
using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Runtime.Core;
using DomainTokens = global::SharpMarker.Domain;
using DrawingHandleNames = SharpMarker.Interaction.Names.DrawingHandleNames;

namespace SharpMarker.Interaction.Canvas;

internal sealed class MoveSession : SceneGesture<IMoveContext>
{
    private readonly Point2 _start;

    private readonly ShapeId[] _ids;

    private readonly FrozenSet<ShapeId> _editable;

    private Vector2 _delta;

    private bool _moved;

    private readonly Rect2? _movingBounds;

    private readonly Rect2? _fixedBounds;

    private readonly SmartGuides? _guides;

    private readonly ImmutableArray<AttachedArrow> _arrows;

    private readonly float _holdPixels;

    private MoveVisual? _captured;

    /// <param name="holdPixels">How far on screen the pointer travels before a second click's press moves anything: its click radius.</param>
    internal MoveSession( IMoveContext app, Point2 start, float holdPixels ) : base( app )
    {
        _start = start;
        _holdPixels = MathF.Max( LocalNames.DragPixels, holdPixels );
        _ids = app.Selection.ToArray( );
        var selected = _ids.ToFrozenSet( );
        var blocked = Before
            .Shapes.Where( shape => shape is { Locked: true, Group: not null } )
            .Select( shape => shape.Group )
            .ToHashSet( );

        _editable = Before
            .Shapes.Where( shape => selected.Contains( shape.Id ) && !shape.Locked && !blocked.Contains( shape.Group ) )
            .Select( shape => shape.Id )
            .ToFrozenSet( );

        _movingBounds = State.Kinds.SelectionBounds( Before.Shapes.Where( shape => _editable.Contains( shape.Id ) ), State.ShapeContext );
        _fixedBounds = State.Kinds.SelectionBounds( Before.Shapes.Where( shape => selected.Contains( shape.Id ) && !_editable.Contains( shape.Id ) ),
            State.ShapeContext );

        _arrows = Connectors.ArrowsOn( Before, _editable, _editable );
        _guides = SmartGuides.For( app, Before, _editable );
    }

    /// <summary>
    /// The preview of the move so far. A frame built while the pointer rests shows the one before, attached arrows and all, so the frame
    /// finds the document unchanged.
    /// </summary>
    private MoveVisual CaptureVisual( )
    {
        if ( _captured is { } last && last.Offset == _delta )
        {
            return last;
        }

        var moved = _movingBounds is { } box
            ? new Rect2( box.Left + _delta.X, box.Top + _delta.Y, box.Right + _delta.X, box.Bottom + _delta.Y )
            : ( Rect2? ) null;

        var bounds = moved is { } moving && _fixedBounds is { } fixedBox ? moving.Union( fixedBox ) : moved ?? _fixedBounds;
        _captured = new( _editable, _delta, bounds ) { Followers = Connectors.Following( _arrows, Resolve, State.Kinds, State.ShapeContext ) };

        return _captured;
    }

    public override string Label => "Move";

    private Shape Resolve( Shape shape ) => _editable.Contains( shape.Id )
        ? shape with { Placement = shape.Placement with { Origin = shape.Placement.Origin + _delta } }
        : shape;

    public override Outcome Update( InputEvent input )
    {
        if ( Position( input ) is { } point )
        {
            var delta = State.Viewport.ToScene( point ) - _start;
            if ( !_moved && delta.Length * State.Viewport.Zoom < _holdPixels )
            {
                return Outcome.Consumed;
            }

            if ( !_moved )
            {
                State.TakePreview( this, new( Before, Resolve, visual: CaptureVisual ) );
                _moved = true;
            }

            _delta = delta + SnapOffset( delta, input );
        }

        return Outcome.Consumed;
    }

    /// <summary>Alt holds snapping off for as long as it is down.</summary>
    private Vector2 SnapOffset( Vector2 delta, InputEvent input )
    {
        if ( _guides is null || _movingBounds is not { } box )
        {
            return default;
        }

        if ( Mods( input ).HasFlag( Modifiers.Alt ) )
        {
            _guides.Clear( );

            return default;
        }

        return _guides.Snap( box.Translate( delta ) );
    }

    public override void Build( DisplayListBuilder builder, LayoutContext layout ) => _guides?.Build( builder, State.Viewport );

    public override EditResult<Scene>? Commit( ) => _moved ? SceneEdits.Move( Before, _ids, _delta ) : null;
}

internal sealed class ResizeSession : SceneGesture<IResizeContext>
{
    private readonly SelectionHandle _handle;

    private readonly Point2 _press;

    private readonly Shape[] _targets;

    private readonly FrozenSet<ShapeId> _editable;

    private readonly Rect2 _union;

    private readonly SelectionFrame _frame;

    private readonly bool _uniform;

    private readonly FrozenDictionary<ShapeId, ResizeShapeAnchor> _geometry;

    private bool _moved;

    private Point2 _point;

    private Modifiers _mods;

    private Rect2 _target;

    private float _sx = 1;

    private float _sy = 1;

    private readonly SmartGuides? _guides;

    private readonly ImmutableArray<AttachedArrow> _arrows;

    private readonly ConnectorPick? _connector;

    private readonly float _holdPixels;

    /// <summary>The last preview shown, and the frame it was made from, without the attached arrows.</summary>
    private ResizeVisual? _captured;

    private ResizeVisual? _capturedFrame;

    /// <param name="holdPixels">
    /// How far on screen the pointer travels before a second click's press changes anything: its click radius. A bend follows the pointer at
    /// once otherwise, and the other handles after a few pixels.
    /// </param>
    internal ResizeSession( IResizeContext app, SelectionHandle handle, Point2 press, float holdPixels ) : base( app )
    {
        _handle = handle;
        _press = press;
        _holdPixels = IsBend ? holdPixels : MathF.Max( LocalNames.DragPixels, holdPixels );
        var selected = app.Selection.ToHashSet( );
        _targets = Before
            .Shapes.Where( shape => selected.Contains( shape.Id ) )
            .ToArray( );

        _frame = SelectionFrame.For( _targets, State.Kinds, State.ShapeContext )!;
        _union = _frame.Bounds;
        _uniform = _targets.Length > 1 &&
                   _targets.Any( shape => MathF.Abs( MathF.IEEERemainder( shape.Placement.Rotation - _frame.Angle, MathF.PI / 2 ) ) > 0.0001f );

        var blocked = Before
            .Shapes.Where( shape => shape is { Locked: true, Group: not null } )
            .Select( shape => shape.Group )
            .ToHashSet( );

        _editable = _targets
            .Where( shape => !shape.Locked && !blocked.Contains( shape.Group ) )
            .Select( shape => shape.Id )
            .ToFrozenSet( );

        var anchors = new Dictionary<ShapeId, ResizeShapeAnchor>( );
        foreach ( var shape in _targets )
        {
            var kind = State.Kinds.For( shape );
            var font = kind
                .Properties( shape )
                .Fields.FirstOrDefault( field => field.Id.Value == DomainTokens.DrawingPropertyNames.FontSize )
                ?.Value as PropertyValue.Number;

            var local = kind.LocalBounds( shape, State.ShapeContext );
            var fixedAnchor = _targets.Length == 1 ? _handle.Anchor : ResizeAnchor.TopLeft;
            anchors.Add( shape.Id, new( local, shape.Placement.Transform( local ), State.Kinds.WorldBounds( shape, State.ShapeContext )
                .Center, font?.Value, fixedAnchor, ResizeVisual.AnchorPoint( local, fixedAnchor ) ) );
        }

        _geometry = anchors.ToFrozenDictionary( );
        _guides = SnapsEdges ? SmartGuides.For( app, Before, _editable ) : null;
        _arrows = Connectors.ArrowsOn( Before, _editable, _editable );
        _connector = CreateConnectorPick( app );
    }

    private ConnectorPick? CreateConnectorPick( IResizeContext app )
    {
        if ( !IsArrowEnd || !app.ArrowsAttach )
        {
            return null;
        }

        var end = _handle.Id.Value == DomainTokens.DrawingHandleNames.Start ? ArrowEnd.Start : ArrowEnd.End;
        var other = Connectors.OtherAttachment( _targets[0], end );
        var target = Before.Shapes.FirstOrDefault( shape => shape.Id == other );

        return new( app, Before ) { Attached = target };
    }

    internal bool IsBend => _handle.Id.Value == DomainTokens.DrawingHandleNames.Bend;

    public bool WarnSkippedLocks => _handle.Id.Value != DomainTokens.DrawingHandleNames.Bend;

    public override string Label => _handle.Id.Value == DomainTokens.DrawingHandleNames.Bend ? "Bend arrow" : "Resize";

    /// <summary>The handle is one end of a single arrow, which attaches where it is dropped.</summary>
    private bool IsArrowEnd => _targets.Length == 1 &&
                               Connectors.IsArrow( _targets[0] ) &&
                               _handle.Id.Value is DomainTokens.DrawingHandleNames.Start or DomainTokens.DrawingHandleNames.End;

    /// <summary>
    /// The preview of the resize so far. A frame built while nothing it depends on changed shows the one before, attached arrows and all, so
    /// the frame finds the document unchanged.
    /// </summary>
    private ResizeVisual CaptureVisual( )
    {
        var visual = FrameVisual( );
        if ( _captured is { } last && visual == _capturedFrame )
        {
            return last;
        }

        _capturedFrame = visual;
        _captured = visual with
        {
            Followers = Connectors.Following( _arrows, shape => visual.Resolve( shape, State.Kinds, State.ShapeContext ), State.Kinds, State.ShapeContext )
        };

        return _captured;
    }

    private ResizeVisual FrameVisual( )
    {
        var mode = _handle.KindHandle ? ResizeMode.KindHandle : _targets.Length == 1 ? ResizeMode.SingleShape : ResizeMode.Group;
        var space = mode == ResizeMode.SingleShape ? ResizeSpace.ShapeLocal :
            mode == ResizeMode.Group && MathF.Abs( _frame.Angle ) > 0.0001f ? ResizeSpace.SelectionAxes : ResizeSpace.SceneWorld;

        var original = space == ResizeSpace.ShapeLocal ? _geometry[_targets[0].Id].LocalBounds : _union;

        return new( _editable, mode, space, _geometry, original, _target,
            _sx, _sy, _handle.Id, _point, _mods )
        { FrameToWorld = _frame.ToWorld, FrameAngle = _frame.Angle };
    }

    public override Outcome Update( InputEvent input )
    {
        if ( Position( input ) is not { } screen || !_moved && (screen - _press).Length < _holdPixels )
        {
            return Outcome.Consumed;
        }

        if ( !_moved )
        {
            State.TakePreview( this, new( Before, Resolve, visual: CaptureVisual ) );
            _moved = true;
        }

        _mods = Mods( input );
        _point = SnappedPoint( State.Viewport.ToScene( screen ) );
        _connector?.Hover( _point, _mods );

        var basis = _union;
        var point = _targets.Length > 1 ? _frame.FromWorld.Transform( _point ) : _point;
        if ( _targets.Length == 1 && !_handle.KindHandle )
        {
            basis = _geometry[_targets[0].Id].LocalBounds;
            _targets[0]
                .Placement.Transform( basis )
                .TryInverse( out var inverse );

            point = inverse.Transform( _point );
        }

        _target = Target( basis, point, _handle.Id.Value );
        _sx = basis.Width == 0 ? 1 : _target.Width / basis.Width;
        _sy = basis.Height == 0 ? 1 : _target.Height / basis.Height;
        var image = _targets.Length == 1 &&
                    State
                        .Kinds.For( _targets[0] )
                        .Capabilities.HasFlag( ShapeCapabilities.Image );

        var corner = _handle.Id.Value.Length == 2;
        var aspect = _uniform ||
                     (image
                         ? corner && !_mods.HasFlag( Modifiers.Shift )
                         : _mods.HasFlag( Modifiers.Shift ) ||
                           _targets.Length == 1 &&
                           State
                               .Kinds.For( _targets[0] )
                               .Capabilities.HasFlag( ShapeCapabilities.KeepAspect ));

        if ( aspect )
        {
            // CalculateResizeTarget reference: expand the shorter dimension, preserve the dragged anchor.
            _sx = _handle.Id.Value is DrawingHandleNames.E or DrawingHandleNames.W ? _sx :
                _handle.Id.Value is DrawingHandleNames.N or DrawingHandleNames.S ? _sy : MathF.Max( _sx, _sy );

            _sy = _sx;
            _target = AtAnchor( basis, _target, _sx, _handle.Anchor );
        }

        return Outcome.Consumed;
    }

    /// <summary>Only an upright shape's frame edge lies on a guide, and a shape that keeps its proportions moves both edges at once.</summary>
    private bool SnapsEdges => !_handle.KindHandle &&
                               _targets.All( shape => shape.Placement.Rotation == 0 ) &&
                               !_targets.Any( shape => State
                                   .Kinds.For( shape )
                                   .Capabilities.HasFlag( ShapeCapabilities.KeepAspect ) );

    private Point2 SnappedPoint( Point2 point )
    {
        if ( _guides is null )
        {
            return point;
        }

        if ( _mods.HasFlag( Modifiers.Alt ) )
        {
            _guides.Clear( );

            return point;
        }

        var id = _handle.Id.Value;

        return _guides.SnapEdges( point, id.Contains( 'e' ) || id.Contains( 'w' ), id.Contains( 'n' ) || id.Contains( 's' ), _union );
    }

    public override void Build( DisplayListBuilder builder, LayoutContext layout )
    {
        _guides?.Build( builder, State.Viewport );
        _connector?.Build( builder, State.Viewport );
    }

    private Shape Resolve( Shape shape ) => FrameVisual( )
        .Resolve( shape, State.Kinds, State.ShapeContext );

    public override EditResult<Scene>? Commit( )
    {
        if ( !_moved )
        {
            return null;
        }

        if ( _editable.Count == 0 )
        {
            return new( Before, EditRefusal.AllLocked );
        }

        var visual = FrameVisual( );
        var result = SceneEdits.Transform( Before, _editable, shape => visual.Resolve( shape, State.Kinds, State.ShapeContext ) );
        if ( _connector is null || !result.Success )
        {
            return result;
        }

        var end = _handle.Id.Value == DomainTokens.DrawingHandleNames.Start ? ArrowEnd.Start : ArrowEnd.End;

        return new( Connectors.Retargeted( result.Value, _targets[0].Id, end, _connector.Target, State.Kinds, State.ShapeContext ) );
    }

    private static Rect2 Target( Rect2 before, Point2 point, string id )
    {
        var left = id.Contains( 'w' ) ? MathF.Min( point.X, before.Right - 1 ) : before.Left;
        var right = id.Contains( 'e' ) ? MathF.Max( point.X, before.Left + 1 ) : before.Right;
        var top = id.Contains( 'n' ) ? MathF.Min( point.Y, before.Bottom - 1 ) : before.Top;
        var bottom = id.Contains( 's' ) ? MathF.Max( point.Y, before.Top + 1 ) : before.Bottom;

        return new( left, top, right, bottom );
    }

    private static Rect2 AtAnchor( Rect2 old, Rect2 target, float scale, ResizeAnchor anchor )
    {
        var x = anchor is ResizeAnchor.BottomRight or ResizeAnchor.TopRight or ResizeAnchor.Right ? old.Right :
            anchor is ResizeAnchor.Top or ResizeAnchor.Bottom ? old.Center.X : old.Left;

        var y = anchor is ResizeAnchor.BottomRight or ResizeAnchor.BottomLeft or ResizeAnchor.Bottom ? old.Bottom :
            anchor is ResizeAnchor.Left or ResizeAnchor.Right ? old.Center.Y : old.Top;

        var width = old.Width * scale;
        var height = old.Height * scale;
        var left = x -
                   (anchor is ResizeAnchor.BottomRight or ResizeAnchor.TopRight or ResizeAnchor.Right ? width :
                       anchor is ResizeAnchor.Top or ResizeAnchor.Bottom ? width / 2 : 0);

        var top = y -
                  (anchor is ResizeAnchor.BottomRight or ResizeAnchor.BottomLeft or ResizeAnchor.Bottom ? height :
                      anchor is ResizeAnchor.Left or ResizeAnchor.Right ? height / 2 : 0);

        return new( left, top, left + width, top + height );
    }
}

file static class LocalNames
{
    /// <summary>How far on screen a press on the selection travels before it moves or resizes anything.</summary>
    internal const float DragPixels = 4;
}
