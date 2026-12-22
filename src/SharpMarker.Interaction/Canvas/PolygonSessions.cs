using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Interaction.Boards;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Canvas;

internal sealed class DrawPolygonSession : SceneGesture<IDrawPolygonContext>, IShapeDragSession
{
    public override PublicationIntent Intent => PublicationIntent.AdmittedContent;

    private readonly Point2 _start;

    public Style Style { get; set; }

    private readonly PolygonGenerator _generator;

    private readonly ShapeId _id = ShapeId.New( );

    private Point2 _end;

    private bool _constrain;

    private Point2? _pointer;

    internal DrawPolygonSession( IDrawPolygonContext app, Point2 start, Style style ) : base( app )
    {
        _start = _end = start;
        Style = style;
        var generator = app.Session.Tools.Polygon;
        _generator = generator.Kind == PolygonGeneratorKind.Freeform ? new( PolygonGeneratorKind.Regular ) : generator;
        State.TakePreview( this, new( Before, shape => shape, Shape ) );
    }

    public override string Label => "Polygon";

    public override Outcome Update( InputEvent input )
    {
        if ( Position( input ) is { } screen )
        {
            _end = State.Viewport.ToScene( screen );
            _pointer = screen;
            var mods = input is PointerMoved moved ? moved.Mods : (( PointerButton ) input).Mods;
            _constrain = mods.HasFlag( Modifiers.Shift );
        }

        return Outcome.Consumed;
    }

    private Shape Shape( )
    {
        var world = PolygonGeneratorGeometry.Generate( _generator, _start, _end, _constrain );
        var left = world.Min( point => point.X );
        var top = world.Min( point => point.Y );
        var width = world.Max( point => point.X ) - left;
        var generator = _generator.Kind == PolygonGeneratorKind.Parallelogram
            ? _generator with { Skew = MathF.CopySign( MathF.Min( width, MathF.Max( 1, width / 4 ) ), _end.X - _start.X ) }
            : _generator;

        return new PolygonShape
        {
            Id = _id,
            Placement = new( new( left, top ), 0 ),
            Style = Style,
            Generator = generator,
            Vertices = [.. world.Select( point => new Point2( point.X - left, point.Y - top ) )]
        };
    }

    /// <summary>Whether the drag is too small to commit a polygon, which is also when the size badge stays hidden.</summary>
    private bool IsTiny( )
    {
        var pixels = (_end - _start) * State.Viewport.Zoom;

        return MathF.Abs( pixels.X ) < ShapeDrag.MinimumPixels || MathF.Abs( pixels.Y ) < ShapeDrag.MinimumPixels;
    }

    /// <summary>The box of the polygon as it is generated, which a Shift constraint squares.</summary>
    private string SizeText( )
    {
        var world = PolygonGeneratorGeometry.Generate( _generator, _start, _end, _constrain );
        var left = world.Min( point => point.X );
        var top = world.Min( point => point.Y );
        var right = world.Max( point => point.X );
        var bottom = world.Max( point => point.Y );

        return ShapeSizeBadge.BoxText( new( left, top, right, bottom ), App.UiText.Paint );
    }

    public override void Build( DisplayListBuilder builder, LayoutContext layout )
    {
        if ( _pointer is not { } pointer || IsTiny( ) || !ShapeSizeBadge.IsEnabled( State ) )
        {
            return;
        }

        ShapeSizeBadge.Add( builder, SizeText( ), pointer, layout.Viewport );
    }

    public override EditResult<Scene>? Commit( ) => IsTiny( ) ? null : SceneEdits.Add( Before, [Shape( )] );
}

internal sealed class FreeformPolygonDraft( IFreeformPolygonContext app, Point2 first )
{
    private readonly Scene _before = app.Scene;

    private readonly Style _style = app.Session.Tools.StyleFor( Tool.Polygon );

    private readonly ShapeId _id = ShapeId.New( );

    private readonly List<Point2> _points = [first];

    private InkBlock _block = new( [first], null );

    private Rect2 _bounds = Rect2.FromPoints( first, first );

    private readonly StrokeShape _stroke = new( )
    {
        Id = ShapeId.New( ),
        Placement = default,
        Style = app.Session.Tools.StyleFor( Tool.Polygon ) with { Fill = null },
        Points = []
    };

    private Point2 _pointer = first;

    /// <summary>How soon a click must follow the last one to finish the polygon as a double click.</summary>
    private static readonly TimeSpan DoubleClickTime = TimeSpan.FromMilliseconds( 400 );

    /// <summary>How near the last click a click must land to finish the polygon as a double click, in pixels.</summary>
    private const float DoubleClickPixels = 6;

    private readonly ClickSequence _clicks = new( DoubleClickTime, DoubleClickPixels );

    internal bool Stale => app.Scene != _before || app.Session.Tools.CurrentTool != Tool.Polygon;

    internal bool Empty => _points.Count == 0;

    internal void FirstClick( PointerButton input )
    {
        _clicks.Record( input.Position, input.Timestamp );
    }

    internal bool Click( PointerButton input )
    {
        var point = app.Viewport.ToScene( input.Position );
        _pointer = point;
        var doubleClick = _clicks.Follows( input.Position, input.Timestamp, app.Clock );
        _clicks.Record( input.Position, input.Timestamp );
        if ( doubleClick && PolygonGeneratorGeometry.NonCollinear( _points ) )
        {
            return true;
        }

        if ( _points.Count < 10_000 && !_points.Contains( point ) )
        {
            _points.Add( point );
            Refresh( );
        }

        return false;
    }

    internal void Move( Point2 screen ) => _pointer = app.Viewport.ToScene( screen );

    internal void Backspace( )
    {
        if ( _points.Count > 0 )
        {
            _points.RemoveAt( _points.Count - 1 );
            if ( _points.Count > 0 )
            {
                Refresh( );
            }
        }

        _clicks.Forget( );
    }

    internal Outcome Finish( )
    {
        if ( app.Scene != _before || !PolygonGeneratorGeometry.NonCollinear( _points ) )
        {
            app.Tell( app.UiText.Canvas.InvalidPolygon );

            return Outcome.Consumed;
        }

        var left = _points.Min( point => point.X );
        var top = _points.Min( point => point.Y );
        var polygon = new PolygonShape
        {
            Id = _id,
            Placement = new( new( left, top ), 0 ),
            Style = _style,
            Generator = new( PolygonGeneratorKind.Freeform ),
            Vertices = [.. _points.Select( point => new Point2( point.X - left, point.Y - top ) )]
        };

        return app.Apply( SceneEdits.Add( _before, [polygon] ), "Polygon", intent: PublicationIntent.AdmittedContent );
    }

    private void Refresh( )
    {
        _block = new( [.. _points], null );
        _bounds = new( _points.Min( point => point.X ), _points.Min( point => point.Y ), _points.Max( point => point.X ), _points.Max( point => point.Y ) );
    }

    internal void Build( DisplayListBuilder builder )
    {
        var box = _bounds
            .Union( Rect2.FromPoints( _pointer, _pointer ) )
            .Inflate( _style.Width / 2 + 2 );

        builder.Add( new( new( NodeLayer.Live, LocalNames.PolygonDraft, 0 ), box, NodeSpace.World, new InkVisual( _stroke, _block, [_pointer] ) ) );
    }
}

file static class LocalNames
{
    internal const string PolygonDraft = "polygon-draft";
}
