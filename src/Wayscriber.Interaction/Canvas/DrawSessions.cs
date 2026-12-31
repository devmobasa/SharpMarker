using System.Collections.Immutable;
using Wayscriber.Domain;
using Wayscriber.Interaction.Input;
using Wayscriber.Interaction.Runtime.Core;

namespace Wayscriber.Interaction.Canvas;

internal abstract class SceneGesture<TContext>( TContext app ) : IEditSession where TContext : ISceneGestureContext
{
    public virtual PublicationIntent Intent => PublicationIntent.Edit;

    protected TContext App { get; } = app;

    protected Scene Before { get; } = app.Scene;

    protected TContext State => App;

    public abstract string Label { get; }

    public abstract Outcome Update( InputEvent input );

    /// <summary>The gesture's result, from what it holds itself and never from the shared preview, which another owner may hold.</summary>
    public abstract EditResult<Scene>? Commit( );

    public virtual void Cancel( ) => State.ReleasePreview( this );

    public virtual void Build( DisplayListBuilder builder, LayoutContext layout )
    {
    }

    protected static Modifiers Mods( InputEvent input ) => input switch
    {
        PointerMoved motion => motion.Mods,
        PointerButton button => button.Mods,
        _ => Modifiers.None
    };

    protected static Point2? Position( InputEvent input ) => input switch
    {
        PointerMoved motion => motion.Position,
        PointerButton { Button: MouseButton.Left, Pressed: false } button => button.Position,
        _ => null
    };
}

internal sealed class DrawShapeSession : SceneGesture<IDrawShapeContext>, IShapeDragSession
{
    public override PublicationIntent Intent => PublicationIntent.AdmittedContent;

    private readonly Point2 _start;

    private readonly Tool _tool;

    private readonly ArrowDefaults _arrow;

    private readonly RedactionDefaults _redaction;

    private readonly float _labelSize;

    internal DrawShapeSession( IDrawShapeContext app, Point2 start, Tool tool, Style style ) : base( app )
    {
        _start = start;
        _end = start;
        _tool = tool;
        _arrow = app.Session.Tools.Arrow;
        _redaction = app.Session.Tools.Redaction;
        _labelSize = Math.Clamp( app.Session.Tools.Text.Size * 0.6f, 10, 28 );
        Style = style;
        if ( tool == Tool.Arrow && app.ArrowsAttach )
        {
            _connector = new( app, Before );
            _connector.Hover( start, Modifiers.None );
            _connector.Attached = _connector.Hovered;
        }

        State.TakePreview( this, new( Before, shape => shape, Shape ) );
    }

    private readonly ConnectorPick? _connector;

    private readonly ShapeId _id = ShapeId.New( );

    private Point2 _end;

    public Style Style { get; set; }

    private Point2? _pointer;

    public override string Label => ToolCaptions.HistoryName( _tool );

    public override Outcome Update( InputEvent input )
    {
        if ( Position( input ) is { } point )
        {
            _end = State.Viewport.ToScene( point );
            _pointer = point;
            HoverTarget( input );
        }

        return Outcome.Consumed;
    }

    private void HoverTarget( InputEvent input )
    {
        _connector?.Hover( _end, Mods( input ) );
        if ( _connector is not null && Mods( input ).HasFlag( Modifiers.Alt ) )
        {
            _connector.Attached = null;
        }
    }

    internal RedactionShape? Redaction => _tool == Tool.Redaction ? RedactionDraft( ) : null;

    private RedactionShape RedactionDraft( )
    {
        var box = Rect2.FromPoints( _start, _end );

        return new RedactionShape
        {
            Id = _id,
            Placement = new( new( box.Left, box.Top ), 0 ),
            Style = Style,
            Area = new( _redaction.Area, new( box.Width, box.Height ) ),
            Mode = _redaction.Mode,
            Strength = State.Session.Tools.Redaction.Strength
        };
    }

    private Shape Shape( )
    {
        var box = Rect2.FromPoints( _start, _end );
        var placement = new Placement( new( box.Left, box.Top ), 0 );
        var style = Style;
        var delta = _end - _start;

        return _tool switch
        {
            Tool.Line => new LineShape
            {
                Id = _id,
                Placement = new( _start, 0 ),
                Style = style,
                End = new( delta.X, delta.Y )
            },
            Tool.Arrow => new ArrowShape
            {
                Id = _id,
                Placement = new( _start, 0 ),
                Style = style,
                End = new( delta.X, delta.Y ),
                ArrowStyle = _arrow.Style,
                Heads = _arrow.Heads,
                Bend = _arrow.Bend,
                HeadLength = _arrow.HeadLength,
                HeadAngle = _arrow.HeadAngle,
                LabelSize = _labelSize,
                Label = _arrow.Numbered ? Before.NextArrowLabel : null,
                StartAttachment = _connector?.Attached?.Id,
                EndAttachment = _connector?.Target
            },
            Tool.Redaction => RedactionDraft( ),
            Tool.Rectangle => new RectangleShape
            {
                Id = _id,
                Placement = placement,
                Style = style,
                Size = new( box.Width, box.Height )
            },
            _ => new EllipseShape
            {
                Id = _id,
                Placement = placement,
                Style = style,
                Size = new( box.Width, box.Height )
            }
        };
    }

    /// <summary>Whether the drag is too small to commit a shape, which is also when the size badge stays hidden.</summary>
    private bool IsTiny( )
    {
        var pixels = (_end - _start) * State.Viewport.Zoom;
        if ( _tool is Tool.Line or Tool.Arrow )
        {
            return MathF.Abs( pixels.X ) < ShapeDrag.MinimumPixels && MathF.Abs( pixels.Y ) < ShapeDrag.MinimumPixels;
        }

        return MathF.Abs( pixels.X ) < ShapeDrag.MinimumPixels || MathF.Abs( pixels.Y ) < ShapeDrag.MinimumPixels;
    }

    private string SizeText( )
    {
        if ( _tool is Tool.Line or Tool.Arrow )
        {
            return ShapeSizeBadge.LengthText( _end - _start, App.UiText.Paint );
        }

        return ShapeSizeBadge.BoxText( Rect2.FromPoints( _start, _end ), App.UiText.Paint );
    }

    public override void Build( DisplayListBuilder builder, LayoutContext layout )
    {
        _connector?.Build( builder, State.Viewport );
        if ( _pointer is not { } pointer || IsTiny( ) || !ShapeSizeBadge.IsEnabled( State ) )
        {
            return;
        }

        ShapeSizeBadge.Add( builder, SizeText( ), pointer, layout.Viewport );
    }

    public override EditResult<Scene>? Commit( )
    {
        if ( IsTiny( ) )
        {
            return null;
        }

        if ( _tool == Tool.Arrow && _arrow.Numbered && Before.NextArrowLabel == int.MaxValue )
        {
            return new( Before, EditRefusal.CounterExhausted );
        }

        var result = SceneEdits.Add( Before, [Shape( )] );

        return result.Success && _tool == Tool.Arrow && _arrow.Numbered
            ? result with { Value = result.Value with { NextArrowLabel = Before.NextArrowLabel + 1 } }
            : result;
    }
}

internal sealed class EraseSession : SceneGesture<IEraseContext>
{
    private const float DiagonalToleranceScale = 1.4142136f;

    private const float ClipEpsilon = 0.01f;

    private Point2 _previous;

    private readonly Dictionary<ShapeId, int> _positions;

    private readonly HashSet<ShapeId> _targets = [];

    private ImmutableStack<ShapeId> _hidden = ImmutableStack<ShapeId>.Empty;

    private readonly HashSet<GroupId?> _blocked;

    private readonly SpatialCandidates _index;

    private readonly Dictionary<GroupId, ShapeId[]> _groups;

    internal EraseSession( IEraseContext app, Point2 start ) : base( app )
    {
        _previous = start;
        _blocked = Before
            .Shapes.Where( shape => shape is { Locked: true, Group: not null } )
            .Select( shape => shape.Group )
            .ToHashSet( );

        _index = new( Before, State.Kinds, State.ShapeContext, shape => !shape.Locked && !_blocked.Contains( shape.Group ), painted: true );
        _targets.EnsureCapacity( Before.Shapes.Length );
        _positions = Before
            .Shapes.Select( ( shape, index ) => (shape.Id, index) )
            .ToDictionary( item => item.Id, item => item.index );

        _groups = Before
            .Shapes.Where( shape => shape.Group is not null )
            .GroupBy( shape => shape.Group!.Value )
            .ToDictionary( group => group.Key, group => group
                .Select( shape => shape.Id )
                .ToArray( ) );

        State.TakePreview( this, new( Before, shape => _targets.Contains( shape.Id ) ? null : shape, visual: ( ) => new EraseVisual( _hidden ) ) );
    }

    public override string Label => "Erase";

    public override Outcome Update( InputEvent input )
    {
        if ( Position( input ) is not { } screen )
        {
            return Outcome.Consumed;
        }

        var point = State.Viewport.ToScene( screen );
        var tolerance = State.HitTolerance / State.Viewport.Zoom;
        var reach = tolerance * DiagonalToleranceScale;
        var steps = ( int ) Math.Clamp( Math.Ceiling( (point - _previous).Length / Math.Max( 0.1, tolerance / 2 ) ), 1, 8192 );
        var candidates = _index.Query( Rect2
            .FromPoints( _previous, point )
            .Inflate( reach ) );

        for ( var candidate = 0; candidate < candidates.Count; candidate++ )
        {
            var shapeIndex = candidates[candidate];
            var shape = Before.Shapes[shapeIndex];
            if ( _targets.Contains( shape.Id ) || shape.Locked || _blocked.Contains( shape.Group ) )
            {
                continue;
            }

            if ( !_index.TryClipSegment( shapeIndex, _previous, point, reach + ClipEpsilon, out var tMin, out var tMax ) )
            {
                continue;
            }

            var first = Math.Max( 0, ( int ) MathF.Floor( tMin * steps ) );
            var last = Math.Min( steps, ( int ) MathF.Ceiling( tMax * steps ) );
            for ( var index = first; index <= last; index++ )
            {
                var sample = _previous + (point - _previous) * (( float ) index / steps);
                if ( State.Kinds.WorldHitTest( shape, sample, tolerance, State.ShapeContext ) )
                {
                    if ( shape.Group is { } group )
                    {
                        foreach ( var id in _groups[group] )
                        {
                            _targets.Add( id );
                            _hidden = _hidden.Push( id );
                            _index.Remove( _positions[id] );
                        }
                    }
                    else
                    {
                        _targets.Add( shape.Id );
                        _hidden = _hidden.Push( shape.Id );
                        _index.Remove( shapeIndex );
                    }

                    break;
                }
            }
        }

        _previous = point;

        return Outcome.Consumed;
    }

    public override EditResult<Scene>? Commit( ) => _targets.Count == 0 ? null : SceneEdits.Remove( Before, _targets );
}
