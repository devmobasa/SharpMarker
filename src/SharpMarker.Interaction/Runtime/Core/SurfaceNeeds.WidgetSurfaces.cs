using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;

namespace SharpMarker.Interaction.Runtime.Core;

/// <summary>The toolbar's visibility, pointer and activity, read by its retained motion and layout.</summary>
internal interface IToolbarDisplay
{
    bool ChromeHidesToolbar { get; }

    bool ChromeShrinksToolbar { get; }

    bool HoldHintsShown { get; }

    long DrawnAt { get; }

    Point2? Pointer { get; }

    bool ToolbarMenuOpen { get; }

    Tool? DragHintTool { get; }

    bool OperationBusy { get; }

    bool HasGesture { get; }

    bool MotionReduced { get; }
}

/// <summary>The toolbar and popup's menus, preset slots and eraser readout.</summary>
internal interface IToolbarMenus
{
    Outcome OpenChromeMenu( string pane, Rect2 anchor );

    Outcome OpenToolbarMenu( string pane, Rect2 anchor );

    ImmutableArray<PresetSlot?> PresetSlots { get; }

    (EraserMode Mode, EraserShape Shape) Eraser { get; }
}

internal interface IBoardEditorWidgetsContext : IWidgetSurfaceContext, ISessionRead
{
    Rect2 FreeArea { get; }
}

/// <summary>The board editor's draft, its publication and the picker and name prompt it owns.</summary>
internal interface IBoardEditorContext : IInteractionText
{
    void Show( Board draft );

    void Closed( );

    Outcome Keep( Board draft );

    Outcome PickColor( Rgba color, Rect2 anchor, Action<Rgba> chosen, Action canceled );

    bool IsOpen( ISurface editor );

    Outcome Name( string present, Action<string> named );

    void Close( SurfaceId id );
}
