using System.Collections.Immutable;

namespace SharpMarker.Config;

public sealed partial record DrawingConfig
{
    public DragTool DragTool { get; init; } = DragTool.Pen;

    public DragTool ShiftDragTool { get; init; } = DragTool.Line;

    public DragTool CtrlDragTool { get; init; } = DragTool.Rectangle;

    public DragTool CtrlShiftDragTool { get; init; } = DragTool.Arrow;

    public DragTool TabDragTool { get; init; } = DragTool.Ellipse;

    public bool DragToolHints { get; init; } = true;

    public bool ShapeDragModifierKeys { get; init; } = true;

    public DragToolsConfig DragTools { get; init; } = new( );

    /// <summary>The left binding after its default inherits the flat mapping; a colour remains local to this gesture.</summary>
    public DragBinding LeftDragBinding( DragModifier modifier )
    {
        var binding = DragTools.Left.Binding( modifier );
        var flat = modifier switch
        {
            DragModifier.Shift => ShiftDragTool,
            DragModifier.Ctrl => CtrlDragTool,
            DragModifier.CtrlShift => CtrlShiftDragTool,
            DragModifier.Tab => TabDragTool,
            _ => DragTool
        };

        return binding.Tool == DragTool.Default ? binding with { Tool = flat } : binding;
    }

    public string DefaultColor { get; init; } = "red";

    public float DefaultThickness { get; init; } = DrawingDefaultLimits.DefaultThickness;

    public float MinThickness { get; init; } = DrawingDefaultLimits.DefaultMinThickness;

    public float MaxThickness { get; init; } = DrawingDefaultLimits.DefaultMaxThickness;

    public string FontFamily { get; init; } = FontNames.Sans;

    public ImmutableArray<string> FontCycle { get; init; } = [FontNames.Sans, "Monospace", "Serif"];

    public float FontSize { get; init; } = DrawingDefaultLimits.DefaultFontSize;

    /// <summary>Smoothing passes for new sessions, 0–6; Medium (3) by default, as in Wayscriber. The overlay's Pen feel sets it.</summary>
    public int SmoothingPasses { get; init; } = 3;

    /// <summary>How readily the Shape Pen recognizes shapes, 0–4; Forgiving (3) by default. The overlay's Pen feel sets it.</summary>
    public int RecognitionSensitivity { get; init; } = 3;

    /// <summary>
    /// Whether the Shape Pen puts the lines, rectangles, ovals and triangles it recognizes on a board's paper when they are near it, as
    /// Wayscriber's does; on by default.
    /// </summary>
    public bool ShapeRecognitionPaperSnap { get; init; } = true;

    /// <summary>
    /// Whether a small badge by the pointer shows a rectangle's, oval's or polygon's width and height, or a line's length, while it is
    /// dragged; on by default.
    /// </summary>
    public bool ShowShapeSize { get; init; } = true;

    /// <summary>Moving and resizing snap to other shapes' edges and centres and to the page's, and show a guide line where they do.</summary>
    public bool SmartGuides { get; init; } = true;

    /// <summary>Arrows drawn from or to a shape attach to it and follow it.</summary>
    public bool ArrowsAttach { get; init; } = true;

    /// <summary>
    /// The pause between steps when a drawing replays, or Undo all, Redo all, Step undo or Step redo plays step by step, in milliseconds.
    /// </summary>
    public int ReplayStepMs { get; init; } = ReplayPaceLimits.DefaultMs;

    /// <summary>How many steps Step undo takes back, one at the replay pace, as Wayscriber's <c>custom_undo_steps</c>.</summary>
    public int CustomUndoSteps { get; init; } = DrawingDefaultLimits.DefaultCustomSteps;

    /// <summary>How many steps Step redo brings back, one at the replay pace, as Wayscriber's <c>custom_redo_steps</c>.</summary>
    public int CustomRedoSteps { get; init; } = DrawingDefaultLimits.DefaultCustomSteps;

    /// <summary>
    /// A contrasting halo under pen strokes and shapes: off by default; on always; auto only where the ink is hard to see over a board, a
    /// picture or a frozen desktop, and always over the live desktop. Highlighters and text, which has its own, never get one.
    /// </summary>
    public StrokeHalo StrokeHalo { get; init; } = StrokeHalo.Off;

    public DrawingConfig Normalize( )
    {
        var min = ConfigValues.Clamp( MinThickness, DrawingDefaultLimits.MinimumThickness, DrawingDefaultLimits.MaximumMinThickness,
            DrawingDefaultLimits.DefaultMinThickness );

        var max = ConfigValues.Clamp( MaxThickness, min, DrawingDefaultLimits.MaximumThickness, DrawingDefaultLimits.DefaultMaxThickness );
        var color = DefaultColor
            .Trim( )
            .ToLowerInvariant( );

        if ( color is not (TokenNames.Red
            or TokenNames.Green
            or TokenNames.Blue
            or TokenNames.Yellow
            or TokenNames.Orange
            or TokenNames.Pink
            or TokenNames.Purple
            or TokenNames.White
            or TokenNames.Black) )
        {
            color = "red";
        }

        return (this with
        {
            DragTool = DragToolValues.Flat( DragTool, DragTool.Pen ),
            ShiftDragTool = DragToolValues.Flat( ShiftDragTool, DragTool.Line ),
            CtrlDragTool = DragToolValues.Flat( CtrlDragTool, DragTool.Rectangle ),
            CtrlShiftDragTool = DragToolValues.Flat( CtrlShiftDragTool, DragTool.Arrow ),
            TabDragTool = DragToolValues.Flat( TabDragTool, DragTool.Ellipse ),
            DragTools = DragTools.Normalize( ),
            DefaultColor = color,
            MinThickness = min,
            MaxThickness = max,
            DefaultThickness = ConfigValues.Clamp( DefaultThickness, min, max, DrawingDefaultLimits.DefaultThickness ),
            FontFamily = ConfigValues.Text( FontFamily, FontNames.Sans ),
            FontCycle = ConfigValues.Kept( FontCycle, NormalizedFontCycle( ) ),
            FontSize = ConfigValues.Clamp( FontSize, DrawingDefaultLimits.MinimumFontSize, DrawingDefaultLimits.MaximumFontSize,
                DrawingDefaultLimits.DefaultFontSize ),
            ArrowHeadLength = ConfigValues.Clamp( ArrowHeadLength, ArrowConfigLimits.MinimumHeadLengthPx,
                ArrowConfigLimits.MaximumHeadLengthPx, ArrowConfigLimits.DefaultHeadLengthPx ),
            ArrowHeadAngle = ConfigValues.Clamp( ArrowHeadAngle, ArrowConfigLimits.MinimumHeadAngleDegrees,
                ArrowConfigLimits.MaximumHeadAngleDegrees, ArrowConfigLimits.DefaultHeadAngleDegrees ),
            ArrowStyle = Enum.IsDefined( ArrowStyle ) ? ArrowStyle : DefaultArrowStyle.Standard,
            ArrowHeads = Enum.IsDefined( ArrowHeads ) ? ArrowHeads : DefaultArrowHeads.End,
            SmoothingPasses = Math.Clamp( SmoothingPasses, 0, DrawingDefaultLimits.MaximumSmoothingPasses ),
            RecognitionSensitivity = Math.Clamp( RecognitionSensitivity, 0, DrawingDefaultLimits.MaximumRecognitionSensitivity ),
            ReplayStepMs = Math.Clamp( ReplayStepMs, ReplayPaceLimits.MinimumMs, ReplayPaceLimits.MaximumMs ),
            CustomUndoSteps = Math.Clamp( CustomUndoSteps, DrawingDefaultLimits.MinimumCustomSteps, DrawingDefaultLimits.MaximumCustomSteps ),
            CustomRedoSteps = Math.Clamp( CustomRedoSteps, DrawingDefaultLimits.MinimumCustomSteps, DrawingDefaultLimits.MaximumCustomSteps ),
            StrokeHalo = Enum.IsDefined( StrokeHalo ) ? StrokeHalo : StrokeHalo.Off
        }).WithNormalizedDefaults( ).WithNormalizedReplay( );
    }

    /// <summary>The font families with blanks and repeats dropped, or the shipped three when none were given.</summary>
    private ImmutableArray<string> NormalizedFontCycle( ) => FontCycle.IsDefault
        ? [FontNames.Sans, "Monospace", "Serif"]
        :
        [
            .. FontCycle
                .Where( family => !string.IsNullOrWhiteSpace( family ) )
                .Select( family => family.Trim( ) )
                .Distinct( StringComparer.OrdinalIgnoreCase )
        ];
}
