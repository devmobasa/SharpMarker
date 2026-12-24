using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Presentation;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;
using DomainTokens = global::SharpMarker.Domain;

namespace SharpMarker.Interaction.Canvas;

internal sealed partial class CanvasSurface : ISurface
{
    private readonly ICanvasContext _app;

    private readonly Dictionary<Tool, ICanvasTool> _tools;

    /// <summary>What the pointer is doing on the canvas, moved only by <see cref="CanvasGesture.After"/>.</summary>
    private CanvasGesture _pointer = CanvasGesture.None;

    private RecognitionChip? _recognitionChip;

    /// <summary>Scrolling not yet a whole notch while the spotlight magnifies.</summary>
    private float _spotlightScroll;

    private readonly ScrollAccumulator _highlightScroll = new( );

    /// <summary>The canvas took the Space press for the board, so no shortcut bound to Space ran.</summary>
    private SpaceClaim _spaceClaim;

    private enum SpaceClaim
    {
        None, CanvasHold, TourTap, BackgroundTourTap
    }

    private Point2 _lastPointer;

    private readonly DocumentNodes _documentNodes = new( );

    private DisplayNode? _documentNode;

    private DisplayNode? _backgroundNode;

    private Point2? _brush;

    private readonly SelectionGestures _selection;

    public CanvasSurface( ICanvasContext app )
    {
        _app = app;
        _selection = new( app );
        Presentation = new( app.Clock );
        _tools = new( );
        foreach ( var tool in new[]
                 {
                     Tool.Pen, Tool.ShapePen, Tool.Highlighter, Tool.Line, Tool.Arrow, Tool.Rectangle, Tool.Ellipse, Tool.Polygon, Tool.Eraser,
                     Tool.Redaction, Tool.Stamp
                 } )
        {
            _tools.Add( tool, new CanvasTool( tool, ( point, context ) => tool switch
            {
                Tool.Pen or Tool.ShapePen or Tool.Highlighter =>
                    new DrawStrokeSession( app, point, tool == Tool.Highlighter, tool == Tool.ShapePen, context.Style, context.Pressure ),
                Tool.Stamp => new DrawStampSession( app, point, context.Style ),
                Tool.Polygon => new DrawPolygonSession( app, point, context.Style ),
                Tool.Eraser when app.EraserMode == EraserMode.Pixel => new PixelEraseSession( app, point ),
                Tool.Eraser => new EraseSession( app, point ),
                _ => new DrawShapeSession( app, point, tool, context.Style )
            } ) );
        }
    }

    private ICanvasContext State => _app;

    public SurfaceId Id { get; } = new( SurfaceNames.Canvas );

    public SurfaceTraits Traits => SurfaceTraits.AcceptsKeys | SurfaceTraits.Permanent;

    public int StackOrder => 0;

    public bool WantsKeys => true;

    internal bool HasFreeformDraft => _polygonDraft is not null;

    /// <summary>A gesture under way, a laser stroke being drawn among them, so Escape and the input owner treat it as one.</summary>
    public bool HasGesture => HasPointerGesture || _polygonDraft is not null;

    internal bool HasPointerGesture => _pointer is CanvasGesture.Edit or CanvasGesture.Pan or CanvasGesture.BoardMove || Presentation.Drawing;

    /// <summary>The edit a press began, if one is under way.</summary>
    private IEditSession? Gesture => (_pointer as CanvasGesture.Edit)?.Session;

    /// <summary>An edit a press began is under way, built on the page as the press found it.</summary>
    internal bool HoldsEdit => Gesture is not null;

    /// <summary>The button whose release ends the edit it holds, or that a bend finished early left held; its other presses are swallowed.</summary>
    private MouseButton? HeldButton => _pointer switch
    {
        CanvasGesture.Edit edit => edit.Button,
        CanvasGesture.Held held => held.Button,
        _ => null
    };

    internal PresentationState Presentation { get; }

    /// <summary>The tool the last press resolved to with its modifiers, as a Shift for a line, whose width a stroke under way has.</summary>
    internal Tool? PressTool { get; private set; }

    private bool FrozenPresentation => State.Modal || (_app.Captured ?? _app.PointerOwner)?.Value is not (null or SurfaceNames.Canvas or SurfaceNames.Text);

    private Outcome Tick( long now )
    {
        Presentation.Tick( now, FrozenPresentation );
        _recognitionChip?.Tick( now );

        return Outcome.Ignored;
    }

    internal void UpdatePresentationFreeze( ) => Presentation.Freeze( State.Clock.Timestamp, FrozenPresentation );

    public long? NextDeadline( long now )
    {
        var presentation = Presentation.NextDeadline;
        var chip = _recognitionChip?.NextDeadline;

        return presentation is null ? chip : chip is null ? presentation : Math.Min( presentation.Value, chip.Value );
    }

    public string Cursor( Point2 point )
    {
        if ( _pointer is CanvasGesture.BoardMove )
        {
            return "grabbing";
        }

        if ( WouldMoveBoard( ) && Gesture is null )
        {
            return "grab";
        }

        if ( Gesture is null && State.Session.Tools.CurrentTool == Tool.Text )
        {
            return State.StickyNoteArmed ? "crosshair" : "text";
        }

        if ( Gesture is MoveSession || _pointer is CanvasGesture.Pan )
        {
            return "move";
        }

        var tool = Gesture is null ? State.Session.Tools.CurrentTool : PressTool ?? State.Session.Tools.CurrentTool;
        if ( tool != Tool.Select )
        {
            return "crosshair";
        }

        if ( Gesture is RotateSession )
        {
            return "grabbing";
        }

        if ( Gesture is ResizeSession )
        {
            return _selection.ResizeCursor;
        }

        return _selection.Cursor( point );
    }
}
