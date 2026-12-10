using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Presentation;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Canvas;

internal sealed partial class CanvasSurface
{
    internal bool HoldsShapeDrag => Gesture is IShapeDragSession;

    internal Tool StyleTool => HoldsShapeDrag && PressTool is { } tool ? tool : State.Session.Tools.CurrentTool;

    private bool UsesDrawingThickness( Modifiers mods ) =>
        HoldsShapeDrag || mods.HasFlag( Modifiers.Ctrl ) && _app.CanOfferDragToolHint( mods ) && DragHint( mods ) is not null;

    /// <summary>Changes only the chosen property; a width edit must keep a binding's colour until a colour key replaces it.</summary>
    internal void RestyleShapeDrag( string property )
    {
        if ( Gesture is not IShapeDragSession drag || PressTool is not { } tool || tool == Tool.Redaction )
        {
            return;
        }

        var defaults = State.Session.Tools.StyleFor( tool );
        drag.Style = property switch
        {
            DrawingPropertyNames.Stroke => drag.Style with { Stroke = defaults.Stroke },
            DrawingPropertyNames.Width => drag.Style with { Width = defaults.Width },
            _ => drag.Style
        };
    }

    /// <summary>Only known, reversible press paths may start before a second finger has had time to join.</summary>
    internal TouchPressPolicy ClassifyTouchPress( Point2 point, Modifiers mods )
    {
        if ( ShouldDeferTouchPress( point ) )
        {
            return TouchPressPolicy.Deferred;
        }

        if ( State.ToolLocked || Presentation.Mode == PresentationMode.Highlight )
        {
            return TouchPressPolicy.Provisional;
        }

        var binding = ResolveBinding( MouseButton.Left, mods );
        var tool = ResolveLeftTool( mods, binding.Tool );
        if ( HasIrreversiblePressEffect( tool, mods ) )
        {
            return TouchPressPolicy.Deferred;
        }

        if ( OnlyPoints( tool, mods, primary: true ) )
        {
            return TouchPressPolicy.Provisional;
        }

        if ( !CanBeginRetractableDrawing( tool ) )
        {
            return TouchPressPolicy.Deferred;
        }

        return TouchPressPolicy.Provisional;
    }

    private bool ShouldDeferTouchPress( Point2 point ) =>
        !Contains( point ) || HasGesture || HeldButton is not null || State.Cropping || State.HasPreview || WouldMoveBoard( );

    private bool HasIrreversiblePressEffect( Tool tool, Modifiers mods ) =>
        WouldRefuseDesktopRedaction( tool ) || EndsQuickSelection( tool ) || WouldAddPolygonPoint( tool, mods );

    private bool CanBeginRetractableDrawing( Tool tool ) =>
        _tools.ContainsKey( tool ) && (tool == Tool.Eraser || _app.CanAdmitNewShapes( 1 ));

    private bool WouldMoveBoard( ) => _spaceClaim != SpaceClaim.None && _app is { SpaceHeld: true, BoardMovable: true };

    private bool WouldAddPolygonPoint( Tool tool, Modifiers mods ) => CanAddFreeformPoint( mods, tool ) &&
        State.Session.Tools.Polygon.Kind == PolygonGeneratorKind.Freeform;

    private bool WouldRefuseDesktopRedaction( Tool tool ) => tool == Tool.Redaction &&
        State.Session.Tools.Redaction.Mode is not (RedactionMode.BlackOut or RedactionMode.Secure) &&
        State.Backdrop.IsLive && !State.CaptureEnabled;

    /// <summary>
    /// A press that starts new content must fit the page. Only one that just points starts none: a left press with the Laser or the Spotlight
    /// on. A drag mapped to another button still draws with them on, and a freeform polygon takes its first click before the pointing does.
    /// </summary>
    private bool RefuseNewDrawing( Tool tool, Modifiers mods, bool primary ) => !HasGesture && !OnlyPoints( tool, mods, primary ) &&
        tool is Tool.Pen or Tool.Highlighter or Tool.Line or Tool.Arrow or Tool.Rectangle or Tool.Ellipse or Tool.Callout or Tool.Text or
            Tool.Polygon or Tool.ShapePen or Tool.Stamp or Tool.Redaction && !_app.AdmitNewShapes( 1 );

    /// <summary>Whether <see cref="DrawButton"/> will only point with the press, once a freeform polygon has had its chance to take it.</summary>
    private bool OnlyPoints( Tool tool, Modifiers mods, bool primary ) => primary &&
                                                                    Presentation.Mode != PresentationMode.None &&
                                                                    !(CanAddFreeformPoint( mods, tool ) &&
                                                                      State.Session.Tools.Polygon.Kind == PolygonGeneratorKind.Freeform);

    internal (Tool Tool, Rgba? Color)? DragHint( Modifiers mods )
    {
        if ( HasGesture || _polygonDraft is not null || _app.SpaceHeld || (mods & (Modifiers.Alt | Modifiers.Super)) != Modifiers.None ||
             Modifier( mods ) == DragModifier.None )
        {
            return null;
        }

        var binding = ResolveBinding( MouseButton.Left, mods );
        var tool = ResolveLeftTool( mods, binding.Tool );
        if ( tool == State.Session.Tools.CurrentTool || tool == Tool.Select )
        {
            return null;
        }

        return (tool, BindingColor( binding ));
    }

    public Claim ClaimPointer( Point2 point, MouseButton? button, Modifiers mods )
    {
        if ( button is MouseButton.Right or MouseButton.Middle && ResolveBinding( button.Value, mods ).Tool != DragTool.Default )
        {
            return Claim.Capture;
        }

        return ClaimPointer( point, button );
    }

    private DragModifier Modifier( Modifiers mods )
    {
        if ( mods.HasFlag( Modifiers.Ctrl ) )
        {
            return mods.HasFlag( Modifiers.Shift ) ? DragModifier.CtrlShift : DragModifier.Ctrl;
        }

        if ( mods.HasFlag( Modifiers.Shift ) )
        {
            return DragModifier.Shift;
        }

        return _app.TabHeld ? DragModifier.Tab : DragModifier.None;
    }

    private DragBinding ResolveBinding( MouseButton button, Modifiers mods )
    {
        var drawing = State.Drawing;
        var modifier = Modifier( mods );

        return button switch
        {
            MouseButton.Left => drawing.LeftDragBinding( modifier ),
            MouseButton.Right => drawing.DragTools.Right.Binding( modifier ),
            MouseButton.Middle => drawing.DragTools.Middle.Binding( modifier ),
            _ => new( DragTool.Default, null )
        };
    }

    /// <summary>
    /// A modifier drag maps only from the drawing tools it always mapped from, so Select keeps its Shift box and Polygon its Shift
    /// constraint; the plain drag maps only from Pen, as this version has no unselected base tool. Alt is Wayscriber 0.9's quick select: with any
    /// tool the press selects as Select's does, the tool stays, and Alt wins over a drag mapping. An unfinished polygon keeps its clicks.
    /// </summary>
    private Tool ResolveLeftTool( Modifiers mods, DragTool mapped )
    {
        if ( _polygonDraft is null && mods.HasFlag( Modifiers.Alt ) )
        {
            return Tool.Select;
        }

        var current = State.Session.Tools.CurrentTool;
        var plain = Modifier( mods ) == DragModifier.None;
        if ( _polygonDraft is not null || plain && current != Tool.Pen ||
             !plain && current is not (Tool.Pen or Tool.ShapePen or Tool.Line or Tool.Arrow or Tool.Rectangle or Tool.Ellipse) )
        {
            return current;
        }

        return ToTool( mapped );
    }

    private bool CanAddFreeformPoint( Modifiers mods, Tool tool ) => _polygonDraft is not null ||
        tool == Tool.Polygon && State.Session.Tools.CurrentTool == Tool.Polygon && Modifier( mods ) == DragModifier.None;

    internal static Tool ToTool( DragTool tool ) => tool switch
    {
        DragTool.Select => Tool.Select,
        DragTool.ShapePen => Tool.ShapePen,
        DragTool.Highlighter => Tool.Highlighter,
        DragTool.Line => Tool.Line,
        DragTool.Arrow => Tool.Arrow,
        DragTool.Rectangle => Tool.Rectangle,
        DragTool.Ellipse => Tool.Ellipse,
        DragTool.Polygon => Tool.Polygon,
        DragTool.Stamp => Tool.Stamp,
        DragTool.Callout => Tool.Callout,
        DragTool.Eraser => Tool.Eraser,
        DragTool.Redaction => Tool.Redaction,
        _ => Tool.Pen
    };

    private static Rgba? BindingColor( DragBinding binding )
    {
        if ( string.IsNullOrWhiteSpace( binding.Color ) )
        {
            return null;
        }

        return Rgba.TryParseHex( binding.Color, out var color ) ? color : DrawingColors.Named( binding.Color );
    }

    private Style GestureStyle( Tool tool, Rgba? color )
    {
        var style = State.Session.Tools.StyleFor( tool );

        return color is { } stroke ? style with { Stroke = stroke } : style;
    }

    /// <summary>
    /// Begins a drag of a button mapped to a tool. Text being typed into a shape already on the page is finished and kept first, as a press
    /// outside it does, so the drag cannot erase or move that shape from under its editor; a new draft is not on the page yet, so typing goes
    /// on beside the drag.
    /// </summary>
    private Outcome BeginMappedDrag( PointerButton input, DragBinding binding )
    {
        var finished = _app.FinishPlacedText( );
        var outcome = DrawButton( input with { Button = MouseButton.Left }, ToTool( binding.Tool ), BindingColor( binding ), false );
        _pointer = _pointer.After( CanvasGestureEvent.Bound( input.Button ) );

        return finished.Combine( outcome );
    }
}
