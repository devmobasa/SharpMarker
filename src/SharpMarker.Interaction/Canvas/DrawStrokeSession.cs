using System.Collections.Immutable;
using System.Runtime.InteropServices;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Boards;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Tools;
using SharpMarker.Interaction.Tools.ShapeRecognition;

namespace SharpMarker.Interaction.Canvas;

internal sealed class DrawStrokeSession : SceneGesture<IDrawStrokeContext>
{
    public override PublicationIntent Intent => PublicationIntent.AdmittedContent;

    private const int BlockPoints = 32;

    private const float MinimumSampleDistance = 0.75f;

    private const string RecognitionNode = "shape-recognition";

    private readonly Point2 _origin;

    private readonly List<Point2> _points = [new( 0, 0 )];

    private readonly List<float>? _pressure;

    private readonly float _minimumFraction;

    private float _latestFraction;

    private readonly StrokeShape _stroke;

    private InkBlock? _blocks;

    private int _tailStart;

    private Rect2 _bounds;

    private readonly RecognitionMemo _recognition = new( );

    private readonly bool _recognize;

    private readonly int _sensitivity;

    private readonly Paper _paper;

    /// <summary>The ink's node owner, the stroke's id as text, made once rather than on every frame.</summary>
    private readonly string _owner;

    /// <summary>Counts each change of the points or of the live endpoint's pressure, so a frame without one keeps the ink's node.</summary>
    private int _changes;

    private (int Changes, Shape? Recognized, DisplayNode Ink)? _built;

    public DrawStrokeSession( IDrawStrokeContext app, Point2 origin, bool highlighter, bool recognize, Style style, float? pressure ) : base( app )
    {
        _origin = origin;
        _recognize = recognize && !highlighter;
        _sensitivity = app.RecognitionSensitivity;
        _paper = app.ShapePaper;
        _minimumFraction = app.Tablet.MinimumWidth / ( float ) TabletLimits.FullWidthPercent;
        if ( !highlighter && app.Tablet.Pressure && pressure is { } sample && float.IsFinite( sample ) )
        {
            _latestFraction = Fraction( sample );
            _pressure = [_latestFraction];
        }

        _stroke = new( )
        {
            Id = ShapeId.New( ),
            Placement = new( origin, 0 ),
            Style = style,
            Kind = highlighter ? StrokeKind.Highlighter : StrokeKind.Pen,
            Points = [new( 0, 0 )]
        };

        _owner = _stroke.Id.Value.ToString( );
        State.TakePreview( this, new( Before, shape => shape, Snapshot, renderAdded: false ) );
    }

    public override string Label => _recognize ? "Draw" : "Stroke";

    internal Shape? Recognized => _recognize ? _recognition.Get( _points, _stroke, _sensitivity, State.Viewport.Zoom, State.ShapeContext, _paper ) : null;

    public override Outcome Update( InputEvent input )
    {
        if ( Position( input ) is { } screen )
        {
            UpdatePressure( input );
            var delta = State.Viewport.ToScene( screen ) - _origin;
            var point = new Point2( delta.X, delta.Y );
            if ( (point - _points[^1]).Length >= MinimumSampleDistance )
            {
                Append( point );
                _changes++;
            }
            else if ( _pressure is not null )
            {
                // A dot keeps its peak. Later samples replace the live endpoint without moving its distance anchor.
                _pressure[^1] = _points.Count == 1 ? MathF.Max( _pressure[0], _latestFraction ) : _latestFraction;
                _changes++;
            }
        }

        return Outcome.Consumed;
    }

    private float Fraction( float sample ) => _minimumFraction + (1 - _minimumFraction) * Math.Clamp( sample, 0, 1 );

    private void UpdatePressure( InputEvent input )
    {
        var pressure = input switch
        {
            PointerMoved motion => motion.Pressure,
            PointerButton button => button.Pressure,
            _ => null
        };

        if ( _pressure is not null && pressure is { } sample && float.IsFinite( sample ) )
        {
            _latestFraction = Fraction( sample );
        }
    }

    private void Append( Point2 point )
    {
        _points.Add( point );
        _pressure?.Add( _latestFraction );
        _bounds = new( MathF.Min( _bounds.Left, point.X ), MathF.Min( _bounds.Top, point.Y ), MathF.Max( _bounds.Right, point.X ),
            MathF.Max( _bounds.Bottom, point.Y ) );

        var sealAt = _pressure is null ? BlockPoints : BlockPoints + 1;
        if ( _points.Count - _tailStart == sealAt )
        {
            _blocks = new( [.. _points.GetRange( _tailStart, BlockPoints )], _blocks )
            {
                Pressure = _pressure is null ? null : [.. _pressure.GetRange( _tailStart, BlockPoints )]
            };
            _tailStart += BlockPoints;
        }
    }

    private StrokeShape Snapshot( ) => _stroke with { Points = [.. _points], Pressure = _pressure is null ? null : [.. _pressure] };

    public override void Build( DisplayListBuilder builder, LayoutContext layout )
    {
        var recognized = Recognized;
        builder.Add( InkNode( recognized ) );
        if ( recognized is not null )
        {
            var painted = State.Kinds.WorldBounds( recognized, State.ShapeContext )
                .Inflate( recognized.Style.Width * 4 + 1 );

            builder.Add( new( new( NodeLayer.Live, RecognitionNode, 0 ), painted, NodeSpace.World, new RecognizedShapeVisual( recognized ) ) );
        }
    }

    /// <summary>The ink drawn so far: its node is kept while no point or pressure changed and the recognized shape is the same.</summary>
    private DisplayNode InkNode( Shape? recognized )
    {
        if ( _built is { } built && built.Changes == _changes && ReferenceEquals( built.Recognized, recognized ) )
        {
            return built.Ink;
        }

        var prototype = recognized is null ? _stroke : _stroke with { Style = _stroke.Style with { Opacity = _stroke.Style.Opacity * 0.3f } };
        var bounds = new Rect2( _bounds.Left + _origin.X, _bounds.Top + _origin.Y, _bounds.Right + _origin.X, _bounds.Bottom + _origin.Y )
            .Inflate( _stroke.Style.Width / 2 );

        var ink = new InkVisual( prototype, _blocks, ImmutableArray.Create( Tail( _points ) ) )
        {
            StableCoverage = _recognize,
            TailPressure = _pressure is null ? null : ImmutableArray.Create( Tail( _pressure ) )
        };

        var node = new DisplayNode( new( NodeLayer.Live, _owner, 0 ), bounds, NodeSpace.World, ink );
        _built = (_changes, recognized, node);

        return node;
    }

    /// <summary>The points or pressures after the last sealed block, read in place.</summary>
    private ReadOnlySpan<T> Tail<T>( List<T> samples ) => CollectionsMarshal.AsSpan( samples )[_tailStart..];

    public override EditResult<Scene> Commit( ) => SceneEdits.Add( Before, [StrokeSmoothing.Finish( Snapshot( ), State.Session.Tools.SmoothingPasses )] );
}
